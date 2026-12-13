<script lang="ts">
  import { SvelteSet } from 'svelte/reactivity';
  import { formatClock } from '../../breakdownUtils';
  import { RAID_EVENT_CATEGORIES, type RaidEvent } from '../../raidReview';

  interface Props {
    events: RaidEvent[];
  }

  let { events }: Props = $props();

  const shown = new SvelteSet(RAID_EVENT_CATEGORIES.map((category) => category.id));
  let player = $state('');

  const players = $derived([...new Set(events.map((event) => event.player))].sort());
  const counts = $derived(
    Object.fromEntries(
      RAID_EVENT_CATEGORIES.map((category) => [
        category.id,
        events.filter((event) => event.category === category.id).length
      ])
    )
  );
  const visible = $derived(
    events.filter((event) => shown.has(event.category) && (!player || event.player === player))
  );

  function toggle(id: RaidEvent['category'], on: boolean) {
    if (on) shown.add(id);
    else shown.delete(id);
  }

  const classSlug = (className: string | null) =>
    (className ?? '').toLowerCase().replaceAll(' ', '-');
</script>

<!-- The raid's events in time order, filtered by category and player. -->
<div class="filters">
  <fieldset>
    <legend>Show</legend>
    {#each RAID_EVENT_CATEGORIES as category (category.id)}
      <label>
        <input
          type="checkbox"
          checked={shown.has(category.id)}
          onchange={(event) => toggle(category.id, event.currentTarget.checked)}
        />
        {`${category.label} (${counts[category.id]})`}
      </label>
    {/each}
  </fieldset>
  <label>
    Player
    <select bind:value={player}>
      <option value="">Everyone</option>
      {#each players as name (name)}<option value={name}>{name}</option>{/each}
    </select>
  </label>
</div>
{#if visible.length}
  <ol class="events" aria-label="Raid timeline">
    {#each visible as event, index (index)}
      <li class={event.category}>
        <time>{formatClock(event.seconds)}</time>
        <span class={['class-name', classSlug(event.className)]}>{event.player}</span>
        {event.text}
      </li>
    {/each}
  </ol>
{:else}
  <p class="hint">No events match these filters.</p>
{/if}

<style>
  .filters {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-end;
    gap: 12px;
    margin-bottom: 10px;
  }

  fieldset {
    display: flex;
    flex-wrap: wrap;
    gap: 4px 14px;
    border: 1px solid var(--bd-line);
    border-radius: 6px;
    margin: 0;
    padding: 6px 10px;
  }

  legend {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
  }

  .events {
    margin: 0;
    padding: 0;
    list-style: none;
    max-height: 520px;
    overflow-y: auto;
    font-variant-numeric: tabular-nums;
  }

  li {
    display: flex;
    gap: 8px;
    padding: 3px 6px;
    border-left: 3px solid transparent;
    border-bottom: 1px solid var(--bd-line);
  }

  li.death,
  li.avoidable {
    border-left-color: var(--bd-cooldown);
  }

  li.soak,
  li.potion,
  li.healthstone {
    border-left-color: var(--bd-line);
  }

  time {
    color: var(--bd-ink-soft);
    min-width: 3.5em;
  }

  .hint {
    color: var(--bd-ink-soft);
  }
</style>
