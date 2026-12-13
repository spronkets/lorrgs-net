<script lang="ts">
  import type { RaidDeath } from '../../models/PlayerBreakdown';

  interface Props {
    deaths: RaidDeath[];
    /** 0 counts the whole fight; n leaves out what happened after the raid's nth death. */
    value?: number;
  }

  let { deaths, value = $bindable(0) }: Props = $props();
</script>

{#if deaths.length}
  <label>
    Ignore events after
    <select bind:value>
      <option value={0}>the whole fight</option>
      {#each deaths.slice(0, 5) as _death, index (index)}
        <option value={index + 1}>{`${index + 1} ${index ? 'deaths' : 'death'}`}</option>
      {/each}
    </select>
  </label>
{/if}
