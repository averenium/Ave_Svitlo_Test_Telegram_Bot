<script lang="ts">
  import { tooltip } from '../lib/tooltip.svelte';
</script>

{#if tooltip.visible}
  <div class="tooltip" style:left="{tooltip.x}px" style:top="{tooltip.y}px" role="tooltip">
    {#each tooltip.lines as line, i (i)}
      <div class:title={i === 0}>{line}</div>
    {/each}
  </div>
{/if}

<style>
  .title {
    font-weight: 600;
  }
</style>
