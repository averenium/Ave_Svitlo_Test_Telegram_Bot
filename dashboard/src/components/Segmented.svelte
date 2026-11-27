<script lang="ts" generics="T extends string | number">
  let { options, value = $bindable(), label }: { options: { value: T; label: string }[]; value: T; label: string } = $props();
</script>

<div class="seg" role="radiogroup" aria-label={label}>
  {#each options as option (option.value)}
    <button
      type="button"
      role="radio"
      aria-checked={value === option.value}
      class:on={value === option.value}
      onclick={() => (value = option.value)}>{option.label}</button
    >
  {/each}
</div>

<style>
  .seg {
    display: inline-flex;
    background: var(--surface-1);
    border-radius: 10px;
    padding: 3px;
    gap: 2px;
  }
  button {
    border: 0;
    background: transparent;
    font-size: 13px;
    padding: 5px 12px;
    border-radius: 8px;
    color: var(--text-2);
    cursor: pointer;
  }
  button.on {
    background: var(--surface);
    color: var(--text);
    box-shadow: 0 0 0 1px var(--border);
  }
</style>
