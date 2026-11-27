<script lang="ts">
  import { api } from '../lib/api';
  import { COMPARE_MIN_DATE } from '../lib/config';
  import { addDays, daysBetween, hours, kyivDate, shortDate } from '../lib/time';
  import { hideTip, showTip } from '../lib/tooltip.svelte';
  import type { CompareResponse, NowGroup } from '../lib/types';
  import Segmented from './Segmented.svelte';

  let {
    groups,
    selected = $bindable(),
    onOpenDay,
    tick = 0,
  }: { groups: NowGroup[]; selected: number[]; onOpenDay: (groupId: number, date: string) => void; tick?: number } = $props();

  const MAX_DAYS = 92;
  /** Початок періоду не раніше першої повної доби даних */
  const clampFrom = (date: string) => (date < COMPARE_MIN_DATE ? COMPARE_MIN_DATE : date);
  const QUARTERS = ['00–06', '06–12', '12–18', '18–24'];

  let period = $state<'7' | '30' | 'range'>('7');
  let rangeFrom = $state(clampFrom(addDays(kyivDate(), -9)));
  let rangeTo = $state(kyivDate());
  let applied = $state({ from: clampFrom(addDays(kyivDate(), -6)), to: kyivDate() });
  /** Дані для порівняння з'являться з першої повної доби */
  const notStarted = $derived(applied.to < COMPARE_MIN_DATE);
  let rangeError = $state<string | null>(null);
  let mode = $state<'groups' | 'quarters'>('groups');

  let data = $state<CompareResponse | null>(null);
  let error = $state<string | null>(null);
  let width = $state(640);
  /** Вибраний інтервал (тап / Enter): деталі під графіком — підказки при наведенні на телефоні недоступні */
  let picked = $state<{ groupId: number; day: number; quarter: number } | null>(null);

  $effect(() => {
    if (period !== 'range') applied = { from: clampFrom(addDays(kyivDate(), -(Number(period) - 1))), to: kyivDate() };
  });

  function applyRange() {
    if (!rangeFrom || !rangeTo) return (rangeError = 'Оберіть обидві дати');
    if (rangeFrom > rangeTo) return (rangeError = 'Початок має бути раніше за кінець');
    if (rangeTo < COMPARE_MIN_DATE) return (rangeError = `Дані є з ${shortDate(COMPARE_MIN_DATE)}`);
    if (daysBetween(rangeFrom, rangeTo) > MAX_DAYS) return (rangeError = `Не більше ${MAX_DAYS} днів`);
    rangeError = null;
    applied = { from: clampFrom(rangeFrom), to: rangeTo };
  }

  function toggle(groupId: number) {
    if (selected.includes(groupId)) {
      if (selected.length > 1) selected = selected.filter((g) => g !== groupId);
    } else {
      // Порядок як у довіднику, а не в порядку кліків
      selected = groups.map((g) => g.groupId).filter((id) => id === groupId || selected.includes(id));
    }
  }

  $effect(() => {
    const ids = [...selected];
    const { from, to } = applied;
    if (ids.length === 0 || from > to) return;
    // Період, що закінчується сьогодні, перезавантажуємо разом з картками
    if (to === kyivDate()) void tick;
    const controller = new AbortController();
    error = null;
    api
      .compare(ids, from, to, controller.signal)
      .then((d) => (data = d))
      .catch((e: Error) => {
        if (e.name !== 'AbortError') error = e.message;
      });
    return () => controller.abort();
  });

  // Геометрія малих графіків: план угору, факт униз від осі; під ними — зміни графіка за день
  const L = 38;
  const MID = 70;
  const AMP = 44;
  const BASE = MID + AMP + 50;
  const changeHeight = (c: number) => Math.min(c, 6) * 7;

  const distribution = $derived.by(() => {
    if (!data) return [];
    if (mode === 'groups')
      return data.groups.map((g) => ({
        label: g.name,
        plan: g.totals.planLightHours,
        fact: g.totals.factLightHours,
        known: g.totals.factKnownHours,
        noPlan: g.totals.daysWithPlan === 0,
      }));
    return QUARTERS.map((q, i) => ({
      label: q,
      plan: data!.groups.reduce((s, g) => s + g.byQuarter[i].planLightHours, 0),
      fact: data!.groups.reduce((s, g) => s + g.byQuarter[i].factLightHours, 0),
      known: data!.groups.reduce((s, g) => s + g.byQuarter[i].factKnownHours, 0),
      noPlan: false,
    }));
  });
  const distMax = $derived(Math.max(10, Math.ceil(Math.max(0, ...distribution.flatMap((r) => [r.plan, r.fact])) / 10) * 10));
</script>

<section>
  <div class="row between head">
    <h2>Порівняння груп</h2>
    <Segmented
      label="Період"
      bind:value={period}
      options={[
        { value: '7', label: 'Тиждень' },
        { value: '30', label: 'Місяць' },
        { value: 'range', label: 'Дати' },
      ]}
    />
  </div>

  {#if period === 'range'}
    <div class="row range">
      <input type="date" bind:value={rangeFrom} min={COMPARE_MIN_DATE} max={kyivDate()} aria-label="Від" oninput={() => (rangeError = null)} />
      <span class="muted">–</span>
      <input type="date" bind:value={rangeTo} min={COMPARE_MIN_DATE} max={kyivDate()} aria-label="До" oninput={() => (rangeError = null)} />
      <button type="button" class="apply" onclick={applyRange}>Показати</button>
      {#if rangeError}<span class="error">{rangeError}</span>{/if}
    </div>
  {/if}

  <div class="row chips">
    <span class="muted">Групи</span>
    {#each groups as g (g.groupId)}
      <!-- Групи без точок теж можна порівняти: буде лише графік -->
      <button
        type="button"
        class="chip-btn"
        class:on={selected.includes(g.groupId)}
        class:noPoints={g.on + g.off === 0}
        title={g.on + g.off === 0 ? 'немає точок моніторингу — лише графік' : undefined}
        onclick={() => toggle(g.groupId)}>{g.name}</button
      >
    {/each}
    <button type="button" class="link" onclick={() => (selected = groups.map((g) => g.groupId))}>усі</button>
    <button type="button" class="link" onclick={() => (selected = groups.filter((g) => g.on + g.off > 0).map((g) => g.groupId))}
      >з точками</button
    >
  </div>

  <div class="panel" bind:clientWidth={width}>
    <div class="muted legend">
      Години зі світлом по 6 год: за графіком угорі, фактично унизу · червоне тло — екстрені · сірі стовпчики — змін графіка за день · штриховка — даних немає · торкніться інтервалу, щоб побачити цифри
    </div>
    {#if notStarted}
      <p class="muted">Порівняння за датами — з {shortDate(COMPARE_MIN_DATE)}: це перша повна доба даних. Поки що дивіться таймлапс за сьогодні.</p>
    {:else if error}
      <p class="error">{error}</p>
    {:else if data}
      {#each data.groups as g (g.groupId)}
        {@const n = g.days.length * 4}
        {@const bw = (width - 32 - L) / n}
        {@const x = (i: number) => L + bw * i}
        {@const every = Math.ceil(g.days.length / 10)}
        <svg width="100%" height={BASE + 20} role="img" aria-label="Група {g.name}: план і факт по 6-годинних інтервалах">
          <defs>
            <pattern id="cmp-hatch-{g.groupId}" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
              <line x1="0" y1="0" x2="0" y2="5" stroke="var(--border-strong)" stroke-width="1" />
            </pattern>
          </defs>
          <text x="0" y="14" font-size="13" font-weight="600" fill="var(--text)">Група {g.name}</text>
          <text x={width - 32} y="14" font-size="11" text-anchor="end" fill="var(--text-2)">
            зі світлом: за графіком {hours(g.totals.planLightHours)} год · фактично {hours(g.totals.factLightHours)} год · змін графіка {g.totals.scheduleChanges}
          </text>

          {#each g.days as day, k (day.date)}
            {#if !day.hasPlan}
              <rect x={x(k * 4)} y={MID - AMP} width={bw * 4} height={AMP} fill="url(#cmp-hatch-{g.groupId})" />
            {/if}
            {#each day.quarters as q, qi (qi)}
              {@const i = k * 4 + qi}
              {#if q.emergency}
                <rect x={x(i)} y={MID - AMP - 2} width={bw} height={2 * AMP + 4} fill="var(--ext-tint)" />
              {/if}
              {#if q.factKnownHours === 0}
                <rect x={x(i)} y={MID} width={bw} height={AMP} fill="url(#cmp-hatch-{g.groupId})" />
              {/if}
            {/each}
          {/each}

          <line x1={L} x2={width - 32} y1={MID - AMP} y2={MID - AMP} stroke="var(--grid)" stroke-width="0.5" />
          <line x1={L} x2={width - 32} y1={MID + AMP} y2={MID + AMP} stroke="var(--grid)" stroke-width="0.5" />
          <text x={L - 6} y={MID - AMP + 4} font-size="11" text-anchor="end" fill="var(--text-3)">6 г</text>
          <text x={L - 6} y={MID + AMP + 4} font-size="11" text-anchor="end" fill="var(--text-3)">6 г</text>

          {#each g.days as day, k (day.date)}
            {#if k > 0}
              <line x1={x(k * 4)} x2={x(k * 4)} y1={MID - AMP} y2={BASE} stroke="var(--grid)" stroke-width="0.5" />
            {/if}
            {#if k % every === 0}
              <text x={x(k * 4) + 3} y={BASE + 14} font-size="11" fill="var(--text-3)">{shortDate(day.date)}</text>
            {/if}
            {#if day.scheduleChanges > 0}
              <rect x={x(k * 4) + 3} y={BASE - changeHeight(day.scheduleChanges)} width={Math.max(2, bw * 4 - 6)} height={changeHeight(day.scheduleChanges)} rx="3" fill="var(--neutral)" />
              {#if g.days.length <= 14}
                <text x={x(k * 4) + bw * 2} y={BASE - changeHeight(day.scheduleChanges) - 4} font-size="11" text-anchor="middle" fill="var(--text-2)">{day.scheduleChanges}</text>
              {/if}
            {/if}
            {#each day.quarters as q, qi (qi)}
              {@const i = k * 4 + qi}
              {@const gap = bw > 4 ? 1 : 0}
              {#if q.planLightHours > 0}
                <rect x={x(i) + gap + 0.5} y={MID - (q.planLightHours / 6) * AMP + 0.5} width={Math.max(1, bw - 2 * gap - 1)} height={(q.planLightHours / 6) * AMP - 1} rx={bw > 6 ? 3 : 0} fill="var(--ix-tint)" stroke="var(--ix)" />
              {/if}
              {#if q.factLightHours > 0}
                <rect x={x(i) + gap} y={MID + 1} width={Math.max(1, bw - 2 * gap)} height={(q.factLightHours / 6) * AMP} rx={bw > 6 ? 3 : 0} fill="var(--ix)" />
              {/if}
              <rect
                x={x(i)}
                y={MID - AMP}
                width={bw}
                height={BASE - MID + AMP}
                fill="transparent"
                role="button"
                tabindex="0"
                aria-label="{g.name}, {shortDate(day.date)}, {QUARTERS[qi]}"
                style="cursor:pointer;outline:none"
                class:picked={picked?.groupId === g.groupId && picked.day === k && picked.quarter === qi}
                onclick={() => (picked = { groupId: g.groupId, day: k, quarter: qi })}
                onkeydown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    picked = { groupId: g.groupId, day: k, quarter: qi };
                  }
                }}
                onmousemove={(e) =>
                  showTip(e, [
                    `${g.name} · ${shortDate(day.date)}, ${QUARTERS[qi]}`,
                    day.hasPlan ? `Світло за графіком: ${hours(q.planLightHours)} год` : 'Графіка на цю дату немає',
                    q.factKnownHours > 0 ? `Світло фактично: ${hours(q.factLightHours)} год` : 'Фактичних даних немає',
                    ...(q.emergency ? ['Діяли екстрені відключення'] : []),
                    `Змін графіка за день: ${day.scheduleChanges}`,
                  ])}
                onmouseleave={hideTip}
              />
            {/each}
          {/each}
          <line x1={L} x2={width - 32} y1={MID} y2={MID} stroke="var(--border-strong)" stroke-width="0.5" />
          <line x1={L} x2={width - 32} y1={BASE} y2={BASE} stroke="var(--grid)" stroke-width="0.5" />
        </svg>
        {#if picked?.groupId === g.groupId && g.days[picked.day]}
          {@const day = g.days[picked.day]}
          {@const q = day.quarters[picked.quarter]}
          <div class="row details">
            <span>
              <b>{shortDate(day.date)}, {QUARTERS[picked.quarter]}</b> ·
              {day.hasPlan ? `світло за графіком ${hours(q.planLightHours)} год` : 'графіка немає'} ·
              {q.factKnownHours > 0 ? `світло фактично ${hours(q.factLightHours)} год` : 'фактичних даних немає'}
              {#if q.emergency}· <span class="ext-text">екстрені</span>{/if}
              · змін графіка за день {day.scheduleChanges}
            </span>
            <button type="button" class="apply" onclick={() => onOpenDay(g.groupId, day.date)}>Відкрити день</button>
          </div>
        {/if}
      {/each}
    {:else}
      <p class="muted">Завантаження…</p>
    {/if}
  </div>

  <div class="row between head">
    <h2>Розподіл годин зі світлом</h2>
    <Segmented
      label="Розріз"
      bind:value={mode}
      options={[
        { value: 'groups', label: 'По групах' },
        { value: 'quarters', label: 'По часу доби' },
      ]}
    />
  </div>
  <div class="panel">
    <div class="muted legend">
      <span class="sw plan"></span> світло за графіком · <span class="sw fact"></span> світло фактично · цифри: за графіком / фактично
    </div>
    {#if notStarted}
      <p class="muted">З'явиться з {shortDate(COMPARE_MIN_DATE)}.</p>
    {:else if data}
      {@const DL = 56}
      {@const rh = mode === 'groups' ? 32 : 52}
      {@const h = rh * distribution.length + 24}
      {@const dx = (v: number) => DL + ((width - 32 - DL - 46) * v) / distMax}
      <svg width="100%" height={h} role="img" aria-label="Сумарні години зі світлом за графіком і фактично">
        {#each [0, 0.25, 0.5, 0.75, 1] as f (f)}
          <line x1={dx(distMax * f)} x2={dx(distMax * f)} y1="4" y2={h - 22} stroke="var(--grid)" stroke-width="0.5" />
          <text x={dx(distMax * f)} y={h - 6} font-size="11" text-anchor="middle" fill="var(--text-3)">{Math.round(distMax * f)} год</text>
        {/each}
        {#each distribution as r, i (r.label)}
          {@const y = 6 + rh * i + rh / 2}
          {@const bh = Math.min(10, rh / 2 - 4)}
          <g
            role="presentation"
            onmousemove={(e) =>
              showTip(e, [
                mode === 'groups' ? `Група ${r.label}` : r.label,
                r.noPlan ? 'Графіка за період немає' : `Світло за графіком: ${hours(r.plan)} год`,
                r.known > 0 ? `Світло фактично: ${hours(r.fact)} год (відомо ${hours(r.known)} год)` : 'Фактичних даних немає',
              ])}
            onmouseleave={hideTip}
          >
            <rect x="0" y={y - rh / 2} width={width} height={rh} fill="transparent" />
            <text x={DL - 10} y={y + 4} font-size="12" text-anchor="end" fill="var(--text)">{r.label}</text>
            <rect x={DL + 0.5} y={y - bh - 1.5} width={Math.max(0, dx(r.plan) - DL - 1)} height={bh} rx="3" fill="var(--ix-tint)" stroke="var(--ix)" />
            {#if r.fact > 0}
              <rect x={DL} y={y + 1.5} width={Math.max(1, dx(r.fact) - DL - 1)} height={bh} rx="3" fill="var(--ix)" />
            {/if}
            <text x={dx(Math.max(r.plan, r.fact)) + 6} y={y + 4} font-size="11" fill="var(--text-2)">
              {r.noPlan ? '—' : hours(r.plan)} / {r.known > 0 ? hours(r.fact) : '—'} год
            </text>
          </g>
        {/each}
      </svg>
    {/if}
  </div>
</section>

<style>
  .head {
    margin: 24px 0 10px;
  }
  .range {
    margin-bottom: 10px;
  }
  .apply {
    height: 32px;
    padding: 0 12px;
    border-radius: 8px;
    border: 1px solid var(--border-strong);
    background: var(--surface);
    cursor: pointer;
  }
  .chips {
    margin-bottom: 10px;
    gap: 4px;
  }
  .chip-btn {
    border: 0;
    background: var(--surface-1);
    border-radius: 8px;
    font-size: 13px;
    padding: 4px 10px;
    cursor: pointer;
    color: var(--text-2);
  }
  .chip-btn.on {
    background: var(--ix-tint);
    color: var(--text);
    box-shadow: 0 0 0 1px var(--ix);
  }
  .chip-btn.noPoints {
    font-style: italic;
  }
  .link {
    border: 0;
    background: none;
    color: var(--ix);
    font-size: 13px;
    cursor: pointer;
    padding: 4px 6px;
  }
  .legend {
    margin-bottom: 4px;
  }
  .details {
    font-size: 13px;
    justify-content: space-between;
    margin: 2px 0 10px;
    padding: 8px 10px;
    background: var(--surface-1);
    border-radius: 10px;
  }
  .ext-text {
    color: var(--ext);
  }
  rect.picked,
  rect[role='button']:focus-visible {
    fill: var(--ix-tint);
  }
  .sw {
    display: inline-block;
    width: 12px;
    height: 8px;
    border-radius: 3px;
    vertical-align: middle;
  }
  .sw.plan {
    background: var(--ix-tint);
    box-shadow: inset 0 0 0 1px var(--ix);
  }
  .sw.fact {
    background: var(--ix);
  }
</style>
