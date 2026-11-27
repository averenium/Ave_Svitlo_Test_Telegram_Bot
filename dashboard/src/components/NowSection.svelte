<script lang="ts">
  import type { NowResponse, OutageEvent } from '../lib/types';
  import { hhmm } from '../lib/time';
  import { hideTip, showTip } from '../lib/tooltip.svelte';

  let { now, selected = $bindable() }: { now: NowResponse; selected: number | null } = $props();

  const sourceName = { Yasno: 'Yasno', Channel: 'канал', Fact: 'факт точок' } as const;

  function eventLine(e: OutageEvent) {
    const scope = e.groupId === null ? 'усе місто' : `група ${now.groups.find((g) => g.groupId === e.groupId)?.name ?? e.groupId}`;
    const sources = [...new Set(e.sources.filter((s) => s.kind === 'Start').map((s) => sourceName[s.source]))].join(', ');
    return { scope, since: hhmm(e.startedAt), sources, probable: e.confidence === 'Probable' };
  }
</script>

{#each now.activeEvents as event (event.id)}
  {@const line = eventLine(event)}
  <div class="banner" class:probable={line.probable}>
    <span class="dot" aria-hidden="true"></span>
    <div>
      <strong>{line.probable ? 'Ймовірно екстрені відключення' : 'Екстрені відключення'}</strong>
      <span class="muted">· {line.scope} · з {line.since} · графіки не діють · джерело: {line.sources}</span>
    </div>
  </div>
{/each}

<div class="kpis">
  <div class="kpi">
    <span class="muted">Точок зі світлом</span>
    <b>{now.pointsOn}<small> з {now.pointsOff + now.pointsOn}</small></b>
  </div>
  <div class="kpi">
    <span class="muted">Груп, де за графіком світло є</span>
    <b>{now.groups.filter((g) => g.plannedOff === false && !g.emergency).length}<small> з {now.groups.length}</small></b>
  </div>
  <div class="kpi">
    <span class="muted">Розбіжностей з графіком</span>
    <b>{now.mismatches}{#if now.activeEvents.length}<small> · під час екстрених не рахуємо</small>{/if}</b>
  </div>
</div>

<div class="cards">
  {#each now.groups as g (g.groupId)}
    <!-- Точки з невідомим станом не показуємо зовсім: рахуємо лише ті, що зі світлом або без -->
    {@const known = g.on + g.off}
    <button
      type="button"
      class="card"
      class:sel={selected === g.groupId}
      class:empty={known === 0}
      onclick={() => (selected = g.groupId)}
      onmousemove={(e) =>
        showTip(e, [
          `Група ${g.name}`,
          `Світло за графіком: ${g.emergency ? 'графік не діє (екстрені)' : g.plannedOff === null ? 'невідомо' : g.plannedOff ? 'немає' : 'є'}`,
          known === 0 ? 'Точок моніторингу немає — лише графік' : `Зі світлом: ${g.on} · без світла: ${g.off}`,
          ...(g.mismatch ? ['Факт не збігається з графіком'] : []),
        ])}
      onmouseleave={hideTip}
    >
      <div class="row between">
        <span class="name">{g.name}</span>
        <span class="icons">
          {#if g.emergency}<span class="em" title="Екстрені відключення">!</span>{/if}
          {#if g.mismatch}<span class="diff" title="Не за графіком">≠</span>{/if}
        </span>
      </div>
      {#if known === 0}
        <div class="muted">немає точок</div>
      {:else}
        <div class="muted"><b class="n">{g.on}</b> з {known} зі світлом</div>
      {/if}
      <div class="sub">
        {g.emergency ? 'графік не діє' : g.plannedOff === null ? 'графік невідомий' : g.plannedOff ? 'за графіком: світла немає' : 'за графіком: світло є'}
      </div>
      <!-- Як у таймлапсі: зверху графік (контур — світло мало бути), знизу факт (заливка — світло є) -->
      <div class="plan-bar" class:lit={g.plannedOff === false && !g.emergency} title="світло за графіком"></div>
      <div class="bar">
        {#if known === 0}
          <i class="hatch" style:flex="1"></i>
        {:else}
          {#if g.on}<i class="lit" style:flex={g.on}></i>{/if}
          {#if g.off}<i class="dark" style:flex={g.off}></i>{/if}
        {/if}
      </div>
    </button>
  {/each}
</div>

<div class="legend muted">
  <span><i class="sw plan"></i>світло за графіком</span>
  <span><i class="sw lit"></i>фактично світло є</span>
  <span><i class="sw dark"></i>світла немає</span>
  <span><i class="sw hatch"></i>немає даних</span>
  <span><span class="em">!</span> екстрені</span>
  <span><span class="diff">≠</span> не за графіком</span>
</div>

<style>
  .banner {
    display: flex;
    align-items: center;
    gap: 10px;
    background: var(--ext-tint);
    border-radius: var(--radius);
    padding: 10px 14px;
    margin-bottom: 12px;
    font-size: 13px;
  }
  .banner.probable {
    background: transparent;
    border: 1px dashed var(--ext);
  }
  .dot {
    width: 10px;
    height: 10px;
    border-radius: 50%;
    background: var(--ext);
    flex: none;
  }
  .kpis {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 8px;
    margin-bottom: 12px;
  }
  .kpi {
    background: var(--surface-1);
    border-radius: var(--radius);
    padding: 12px 14px;
  }
  .kpi b {
    display: block;
    font-size: 22px;
    margin-top: 2px;
  }
  .kpi small {
    font-size: 13px;
    font-weight: 400;
    color: var(--text-2);
  }
  .cards {
    display: grid;
    grid-template-columns: repeat(6, minmax(0, 1fr));
    gap: 8px;
  }
  .card {
    text-align: left;
    border: 0;
    background: var(--surface-1);
    border-radius: var(--radius);
    padding: 10px;
    cursor: pointer;
    transition: box-shadow 0.15s;
  }
  .card:hover:not(:disabled) {
    box-shadow: 0 0 0 1px var(--border-strong);
  }
  .card.sel {
    box-shadow: 0 0 0 2px var(--ix);
  }
  .card.empty {
    opacity: 0.7;
  }
  .name {
    font-size: 17px;
    font-weight: 600;
  }
  .n {
    color: var(--text);
  }
  .sub {
    font-size: 11px;
    color: var(--text-2);
    margin-top: 2px;
  }
  .icons {
    display: flex;
    gap: 4px;
  }
  .em,
  .diff {
    display: inline-grid;
    place-items: center;
    width: 16px;
    height: 16px;
    border-radius: 50%;
    font-size: 11px;
    font-weight: 700;
  }
  .em {
    background: var(--ext);
    color: #fff;
  }
  .diff {
    border: 1px solid var(--text-2);
    color: var(--text-2);
  }
  .plan-bar {
    height: 5px;
    margin-top: 8px;
    border-radius: 3px;
    box-shadow: inset 0 0 0 1px var(--border-strong);
  }
  .plan-bar.lit {
    background: var(--ix-tint);
    box-shadow: inset 0 0 0 1px var(--ix);
  }
  .bar {
    display: flex;
    gap: 2px;
    height: 6px;
    margin-top: 3px;
  }
  .bar i,
  .sw {
    display: block;
    border-radius: 3px;
  }
  .lit {
    background: var(--ix);
  }
  .dark {
    background: var(--surface);
    box-shadow: inset 0 0 0 1px var(--border-strong);
  }
  .hatch {
    background: var(--hatch);
  }
  .plan {
    background: var(--ix-tint);
    box-shadow: inset 0 0 0 1px var(--ix);
  }
  .legend {
    display: flex;
    gap: 14px;
    flex-wrap: wrap;
    margin: 10px 0 0;
  }
  .legend span {
    display: inline-flex;
    align-items: center;
    gap: 6px;
  }
  .sw {
    width: 14px;
    height: 8px;
  }
  @media (max-width: 720px) {
    .cards {
      grid-template-columns: repeat(3, minmax(0, 1fr));
    }
    .kpis {
      grid-template-columns: 1fr;
    }
  }
</style>
