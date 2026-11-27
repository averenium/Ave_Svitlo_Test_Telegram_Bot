<script lang="ts">
  import { onDestroy, untrack } from 'svelte';
  import { api } from '../lib/api';
  import { DATA_START_UTC, TIMELAPSE_MIN_DATE } from '../lib/config';
  import { hhmm, kyivDate, shortDate } from '../lib/time';
  import { hideTip, showTip } from '../lib/tooltip.svelte';
  import type { DayResponse, LightStatus } from '../lib/types';

  let { groupId, date = $bindable(), tick = 0 }: { groupId: number; date: string; tick?: number } = $props();

  const HOUR = 3_600_000;
  const LABEL = 150;
  const ROW = 24;
  const TOP = 30;

  let day = $state<DayResponse | null>(null);
  let error = $state<string | null>(null);
  let width = $state(640);
  /** Позиція відтворення, години від місцевої півночі */
  let t = $state(24);
  let timer: ReturnType<typeof setInterval> | null = null;
  let playing = $state(false);

  /** Момент останнього завантаження: до нього є дані, далі курсор не йде */
  let loadedAt = $state(Date.now());
  const today = $derived(date === kyivDate());
  const dayStart = $derived(day ? Date.parse(day.dayStartUtc) : 0);
  const maxT = $derived(today && day ? Math.min(24, (loadedAt - dayStart) / HOUR) : 24);
  /** Початок даних у годинах доби: 12.11 — 20:40, далі — північ */
  const startH = $derived(day ? Math.min(24, Math.max(0, (DATA_START_UTC - dayStart) / HOUR)) : 0);

  $effect(() => {
    // Порожня або неповна дата (очищений date picker) — лишаємо попередній день
    if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) return;
    const isToday = date === kyivDate();
    // Сьогоднішній день перезавантажуємо разом з картками (tick); минулі дні не змінюються
    if (isToday) void tick;

    // Курсор «на зараз» (або новий день) — після оновлення лишається на «зараз»; пересунутий вручну — не чіпаємо
    const follow = untrack(() => !day || day.date !== date || day.groupId !== groupId || t >= maxT - 0.01);
    const controller = new AbortController();
    error = null;
    api
      .day(groupId, date, controller.signal)
      .then((d) => {
        day = d;
        loadedAt = Date.now();
        if (follow) t = isToday ? Math.min(24, (loadedAt - Date.parse(d.dayStartUtc)) / HOUR) : 24;
      })
      .catch((e: Error) => {
        if (e.name !== 'AbortError') error = e.message;
      });
    return () => controller.abort();
  });

  const x = (h: number) => LABEL + ((width - LABEL - 6) * h) / 24;
  const hOf = (iso: string) => (Date.parse(iso) - dayStart) / HOUR;

  /** Сусідні слоти з однаковою ознакою — один відрізок [from, to) у годинах */
  function runs(flags: boolean[], slotHours: number) {
    const out: { from: number; to: number }[] = [];
    flags.forEach((on, i) => {
      if (!on) return;
      const last = out.at(-1);
      if (last && last.to === i * slotHours) last.to = (i + 1) * slotHours;
      else out.push({ from: i * slotHours, to: (i + 1) * slotHours });
    });
    return out;
  }

  const slotHours = $derived(day ? day.slotMinutes / 60 : 0.5);
  // Графік (знімки Yasno) повний за всю добу — показуємо його цілком; точкою відліку обрізаємо лише факт по точках
  // Підсвічуємо, коли світло МАЛО БУТИ: графік діє, відключення немає й екстрених немає
  const planRuns = $derived(
    day && day.hasPlan ? runs(day.plannedOff.map((off, i) => !off && !day!.emergency[i]), slotHours) : [],
  );
  const emergencyRuns = $derived(day ? runs(day.emergency, slotHours) : []);
  const changes = $derived(day ? day.scheduleChanges : []);

  /** Точки з відомим станом після точки відліку; «невідомі» не показуємо зовсім */
  const points = $derived(
    day
      ? day.points.filter((p) =>
          p.intervals.some((i) => i.status !== 'Unknown' && hOf(i.to) > startH),
        )
      : [],
  );

  function statusAt(intervals: { from: string; to: string; status: LightStatus }[], h: number): LightStatus {
    const at = dayStart + h * HOUR - 1;
    const found = intervals.find((i) => Date.parse(i.from) <= at && at < Date.parse(i.to));
    if (found) return found.status;
    // Курсор на «зараз»: дані закінчуються моментом відповіді API, а годинник браузера вже трохи далі
    const last = intervals.at(-1);
    return last && at >= Date.parse(last.to) && today ? last.status : 'Unknown';
  }

  const summary = $derived.by(() => {
    if (!day) return '';
    const clock = t >= 24 ? '24:00' : hhmm(new Date(dayStart + t * HOUR));
    const statuses = points.map((p) => statusAt(p.intervals, t)).filter((s) => s !== 'Unknown');
    if (statuses.length === 0) return clock;
    return `${clock} · ${statuses.filter((s) => s === 'On').length} з ${statuses.length} зі світлом`;
  });

  function stop() {
    if (timer) clearInterval(timer);
    timer = null;
    playing = false;
  }

  function play() {
    if (playing) return stop();
    if (t >= maxT - 0.01) t = 0;
    playing = true;
    timer = setInterval(() => {
      t = Math.min(maxT, t + 0.25);
      if (t >= maxT) stop();
    }, 110);
  }

  onDestroy(stop);
</script>

<div class="panel">
  <div class="row between">
    <h2>Група {day?.name ?? ''} · {today ? 'сьогодні' : shortDate(date)}</h2>
    <div class="row">
      <span class="muted">{summary}</span>
      <input type="date" bind:value={date} min={TIMELAPSE_MIN_DATE} max={kyivDate()} aria-label="Дата" />
    </div>
  </div>

  {#if error}
    <p class="error">{error}</p>
  {:else if day}
    <div class="row controls">
      <button class="play" type="button" onclick={play} aria-label={playing ? 'Пауза' : 'Відтворити'}>{playing ? '❚❚' : '▶'}</button>
      <input type="range" min="0" max={maxT} step="0.25" bind:value={t} oninput={stop} aria-label="Час доби" />
    </div>

    {@const bottom = TOP + ROW * (points.length + 1)}
    <div bind:clientWidth={width}>
      <svg width="100%" height={bottom + 22} role="img" aria-label="Стан точок групи протягом доби">
        <defs>
          <pattern id="tl-hatch" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
            <line x1="0" y1="0" x2="0" y2="5" stroke="var(--border-strong)" stroke-width="1.5" />
          </pattern>
        </defs>

        <!-- Штриховка лише під рядками точок: графік лишається видимим -->
        {#if startH > 0 && points.length > 0}
          <rect x={x(0)} y={TOP + ROW} width={x(startH) - x(0)} height={bottom - TOP - ROW} fill="url(#tl-hatch)" opacity="0.6" />
          {#if startH >= 2}
            <text x={x(startH) - 6} y={TOP + ROW + 16} font-size="11" text-anchor="end" fill="var(--text-3)">точки — з {hhmm(new Date(DATA_START_UTC))}</text>
          {/if}
        {/if}

        {#each emergencyRuns as r (r.from)}
          <rect x={x(r.from)} y={TOP - 4} width={x(r.to) - x(r.from)} height={bottom - TOP + 4} fill="var(--ext-tint)" />
          <text x={x(r.from) + 4} y="14" font-size="11" font-weight="600" fill="var(--ext)">Екстрені з {hhmm(new Date(dayStart + r.from * HOUR))}</text>
        {/each}

        {#each [0, 3, 6, 9, 12, 15, 18, 21, 24] as h (h)}
          <line x1={x(h)} x2={x(h)} y1={TOP} y2={bottom} stroke="var(--grid)" stroke-width="0.5" />
          <text x={x(h)} y={bottom + 15} font-size="11" text-anchor="middle" fill="var(--text-3)">{String(h).padStart(2, '0')}</text>
        {/each}

        <text x={LABEL - 10} y={TOP + 16} font-size="12" font-weight="600" text-anchor="end" fill="var(--text)">Графік</text>
        {#if !day.hasPlan}
          <text x={LABEL + 6} y={TOP + 16} font-size="11" fill="var(--text-3)">графіка на цю дату немає</text>
        {/if}
        {#each planRuns as r (r.from)}
          <rect x={x(r.from) + 1} y={TOP + 5} width={x(r.to) - x(r.from) - 2} height="14" rx="4" fill="var(--ix-tint)" stroke="var(--ix)" />
        {/each}
        {#each changes as change (change)}
          {@const h = hOf(change)}
          <circle
            cx={x(h)}
            cy={TOP + 12}
            r="4"
            fill="var(--surface)"
            stroke="var(--text-2)"
            stroke-width="1.5"
            role="presentation"
            onmousemove={(e) => showTip(e, ['Графік змінено', hhmm(change)])}
            onmouseleave={hideTip}
          />
        {/each}

        {#each points as point, i (point.channelId)}
          {@const y = TOP + ROW * (i + 1) + 5}
          <g
            role="presentation"
            onmousemove={(e) =>
              showTip(e, [point.street ?? point.address, `@${point.channelId}`, ...(point.subscribers ? [`${point.subscribers} підписників`] : [])])}
            onmouseleave={hideTip}
          >
            <text x={LABEL - 10} y={y + 11} font-size="12" text-anchor="end" fill="var(--text-2)">
              {(point.street ?? point.address).length > 20 ? (point.street ?? point.address).slice(0, 19) + '…' : (point.street ?? point.address)}
            </text>
            {#each point.intervals as interval (interval.from)}
              {@const from = Math.max(startH, hOf(interval.from))}
              {@const to = Math.min(t, hOf(interval.to))}
              {#if to > from && interval.status === 'On'}
                <rect x={x(from) + 1} {y} width={Math.max(2, x(to) - x(from) - 2)} height="14" rx="4" fill="var(--ix)" />
              {/if}
            {/each}
          </g>
        {/each}

        {#if t < 24}
          <line x1={x(t)} x2={x(t)} y1={TOP} y2={bottom} stroke="var(--text)" stroke-width="1.5" />
          <circle cx={x(t)} cy={TOP} r="3" fill="var(--text)" />
        {/if}
      </svg>
    </div>
    <div class="row muted legend">
      <span><i class="sw plan"></i>світло за графіком</span>
      <span><i class="sw lit"></i>світло фактично</span>
      <span>порожньо — світла немає</span>
      {#if emergencyRuns.length}<span><i class="sw ext"></i>екстрені (графік не діє)</span>{/if}
    </div>
    {#if points.length === 0}
      <p class="muted">У цій групі немає точок моніторингу з відомим станом — показано лише графік.</p>
    {/if}
  {:else}
    <p class="muted">Завантаження…</p>
  {/if}
</div>

<style>
  .legend {
    gap: 14px;
  }
  .legend span {
    display: inline-flex;
    align-items: center;
    gap: 6px;
  }
  .sw {
    display: inline-block;
    width: 14px;
    height: 8px;
    border-radius: 3px;
  }
  .sw.plan {
    background: var(--ix-tint);
    box-shadow: inset 0 0 0 1px var(--ix);
  }
  .sw.lit {
    background: var(--ix);
  }
  .sw.ext {
    background: var(--ext-tint);
  }
  .controls {
    margin: 10px 0 4px;
    flex-wrap: nowrap;
  }
  .controls input {
    flex: 1;
  }
  .play {
    width: 34px;
    height: 34px;
    border-radius: 50%;
    border: 1px solid var(--border-strong);
    background: var(--surface);
    cursor: pointer;
    font-size: 12px;
  }
</style>
