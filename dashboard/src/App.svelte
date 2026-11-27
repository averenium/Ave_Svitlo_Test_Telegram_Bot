<script lang="ts">
  import { onDestroy } from 'svelte';
  import Compare from './components/Compare.svelte';
  import NowSection from './components/NowSection.svelte';
  import Segmented from './components/Segmented.svelte';
  import Timelapse from './components/Timelapse.svelte';
  import Tooltip from './components/Tooltip.svelte';
  import { api } from './lib/api';
  import { hhmm, kyivDate } from './lib/time';
  import type { NowResponse } from './lib/types';

  const REFRESH_MS = 60_000;

  // Вибір оператора й групи пам'ятаємо в браузері (лише зручність; збій сховища не заважає роботі)
  function load(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }
  function save(key: string, value: string) {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* приватний режим тощо */
    }
  }

  let dsoId = $state(Number(load('dsoId') ?? 301) === 303 ? 303 : 301);
  let now = $state<NowResponse | null>(null);
  let error = $state<string | null>(null);
  // ?group=30151 у посиланні має пріоритет над збереженим вибором (можна ділитися посиланням на групу)
  const urlGroup = Number(new URLSearchParams(location.search).get('group')) || null;
  if (urlGroup) dsoId = Math.floor(urlGroup / 100) === 303 ? 303 : 301;
  let selectedGroup = $state<number | null>(urlGroup ?? (Number(load('groupId')) || null));
  let compareGroups = $state<number[]>([]);
  let timelapseDate = $state(kyivDate());
  let timelapseEl = $state<HTMLElement>();
  /** Лічильник оновлень: таймлапс і порівняння перезавантажують «сьогоднішні» дані разом із карткам */
  let tick = $state(0);
  let requestSeq = 0;

  async function refresh() {
    // Відповідь на старіший запит (інший оператор або попередній інтервал) не повинна перезаписати новішу
    const seq = ++requestSeq;
    const forDso = dsoId;
    try {
      const data = await api.now(forDso);
      if (seq !== requestSeq || forDso !== dsoId) return;
      now = data;
      error = null;
      tick++;

      // Групу без точок теж можна вибрати: таймлапс і порівняння покажуть графік
      const withPoints = data.groups.filter((g) => g.points > 0);
      if (!data.groups.some((g) => g.groupId === selectedGroup))
        selectedGroup = (withPoints[0] ?? data.groups[0])?.groupId ?? null;
      if (compareGroups.length === 0 || !compareGroups.every((id) => data.groups.some((g) => g.groupId === id)))
        compareGroups = (withPoints.length ? withPoints : data.groups).map((g) => g.groupId);
    } catch (e) {
      if (seq === requestSeq) error = (e as Error).message;
    }
  }

  $effect(() => {
    save('dsoId', String(dsoId));
    compareGroups = [];
    refresh();
  });

  $effect(() => {
    if (selectedGroup) save('groupId', String(selectedGroup));
  });

  // Оновлюємо лише видиму вкладку; після повернення — одразу
  let timer: ReturnType<typeof setInterval> | null = null;
  function startPolling() {
    if (!timer) timer = setInterval(refresh, REFRESH_MS);
  }
  function stopPolling() {
    if (timer) clearInterval(timer);
    timer = null;
  }
  function onVisibility() {
    if (document.hidden) stopPolling();
    else {
      refresh();
      startPolling();
    }
  }
  if (!document.hidden) startPolling();
  document.addEventListener('visibilitychange', onVisibility);
  onDestroy(() => {
    stopPolling();
    document.removeEventListener('visibilitychange', onVisibility);
  });

  function openDay(groupId: number, date: string) {
    selectedGroup = groupId;
    timelapseDate = date;
    timelapseEl?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
</script>

<main>
  <header class="row between">
    <div class="row">
      <h1>Світло в Дніпрі</h1>
      {#if now?.observedAt}
        <span class="live"><i></i>станом на {hhmm(now.observedAt)}</span>
      {/if}
    </div>
    <Segmented
      label="Оператор"
      bind:value={dsoId}
      options={[
        { value: 301, label: 'ДТЕК' },
        { value: 303, label: 'ЦЕК' },
      ]}
    />
  </header>

  {#if error && !now}
    <p class="error">Не вдалося завантажити дані: {error}</p>
  {/if}

  {#if now}
    <NowSection {now} bind:selected={selectedGroup} />

    <div class="gap" bind:this={timelapseEl}>
      {#if selectedGroup}
        {#key selectedGroup}
          <Timelapse groupId={selectedGroup} bind:date={timelapseDate} {tick} />
        {/key}
      {/if}
    </div>

    {#if compareGroups.length}
      <Compare groups={now.groups} bind:selected={compareGroups} onOpenDay={openDay} {tick} />
    {/if}
  {:else if !error}
    <p class="muted">Завантаження…</p>
  {/if}

  <footer class="muted">
    Фактичний стан — точки <a href="https://svitlobot.in.ua" target="_blank" rel="noopener">Svitlobot</a> (збір раз на 5 хв),
    графіки — Yasno (знімок щогодини). Дані на сайті відлічуються з 12.11 20:40.
  </footer>
</main>

<Tooltip />

<style>
  main {
    max-width: 1080px;
    margin: 0 auto;
    padding: 20px 16px 40px;
  }
  header {
    margin-bottom: 14px;
  }
  .live {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    font-size: 12px;
    color: var(--text-2);
    background: var(--surface-1);
    border-radius: 999px;
    padding: 3px 10px;
  }
  .live i {
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background: var(--ix);
  }
  .gap {
    margin-top: 18px;
    scroll-margin-top: 12px;
  }
  footer {
    margin-top: 32px;
  }
  footer a {
    color: inherit;
  }
</style>
