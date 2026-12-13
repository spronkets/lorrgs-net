<script lang="ts">
  import { formatAmount, formatClock } from '../../breakdownUtils';
  import type { ConsumableUse, ResourceBreakdown } from '../../models/PlayerBreakdown';
  import FightChart from './FightChart.svelte';

  interface Props {
    resources: ResourceBreakdown[];
    consumables: ConsumableUse[];
    duration: number;
  }

  let { resources, consumables, duration }: Props = $props();

  const stats = (resource: ResourceBreakdown) =>
    [
      ['Maximum', resource.max],
      ['At the pull', resource.start],
      ['Lowest', resource.lowest],
      ['At the end', resource.ending],
      ['Spent', resource.spent],
      ['Gained', resource.gained],
      ['Wasted', resource.wasted]
    ] as const;
</script>

{#if resources.length === 0}
  <p class="empty">This log has no resource readings for the player.</p>
{/if}

{#each resources as resource (resource.type)}
  <section class="resource" aria-label={resource.name}>
    <h4>{resource.name}</h4>
    <dl class="stats">
      {#each stats(resource) as [label, value] (label)}
        <div>
          <dt>{label}</dt>
          <dd>{formatAmount(value)}</dd>
        </div>
      {/each}
    </dl>

    {#if resource.samples.length > 1}
      <FightChart
        label={`${resource.name} before and after each cast across the fight`}
        {duration}
        yLabel={resource.name}
        yMax={resource.max || undefined}
        series={[
          {
            label: resource.name,
            color: 'var(--bd-series)',
            fill: true,
            points: resource.samples.map((sample) => ({ x: sample.seconds, y: sample.amount }))
          }
        ]}
        markers={consumables.flatMap((use) =>
          use.useSeconds.map((at) => ({ at, color: 'var(--bd-consumable)' }))
        )}
      />
      {#if consumables.length}
        <p class="key">
          <i class="swatch"></i>Dashed: {consumables
            .map((use) => `${use.ability} at ${use.useSeconds.map(formatClock).join(', ')}`)
            .join('; ')}
        </p>
      {/if}
    {/if}

    <div class="tables">
      {#if resource.spentByAbility.length}
        <table>
          <caption>Spent by ability</caption>
          <thead>
            <tr>
              <th scope="col">Ability</th><th scope="col">Casts</th><th scope="col">Total</th><th
                scope="col"
              >
                Per cast
              </th>
            </tr>
          </thead>
          <tbody>
            {#each resource.spentByAbility as spend (spend.ability)}
              <tr>
                <th scope="row">{spend.ability}</th>
                <td>{spend.casts}</td>
                <td>{formatAmount(spend.total)}</td>
                <td>{formatAmount(spend.total / spend.casts)}</td>
              </tr>
            {/each}
          </tbody>
        </table>
      {/if}
      {#if resource.gainsBySource.length}
        <table>
          <caption>Gained by source</caption>
          <thead>
            <tr>
              <th scope="col">Source</th><th scope="col">Times</th><th scope="col">Total</th><th
                scope="col"
              >
                Wasted
              </th>
            </tr>
          </thead>
          <tbody>
            {#each resource.gainsBySource as gain (gain.spellId)}
              <tr>
                <th scope="row">{gain.ability}</th>
                <td>{gain.count}</td>
                <td>{formatAmount(gain.total)}</td>
                <td>{gain.wasted ? formatAmount(gain.wasted) : '–'}</td>
              </tr>
            {/each}
          </tbody>
        </table>
        {#if resource.gainsBySource.some((gain) => /spiritual attunement/i.test(gain.ability))}
          <p class="note">
            Spiritual Attunement returns mana when the player is healed, so damage taken and then
            healed is also a mana source.
          </p>
        {/if}
      {/if}
    </div>
  </section>
{/each}

<style>
  .note {
    margin: 6px 0 0;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .resource + .resource {
    margin-top: 28px;
  }

  h4 {
    margin: 0 0 10px;
  }

  .stats {
    display: flex;
    flex-wrap: wrap;
    gap: 8px 24px;
    margin: 0 0 12px;
  }

  .stats div {
    display: grid;
  }

  dt {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
  }

  dd {
    margin: 0;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
  }

  .tables {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 320px), 1fr));
    gap: 20px;
    margin-top: 16px;
  }

  table {
    width: 100%;
    border-collapse: collapse;
    font-variant-numeric: tabular-nums;
  }

  caption {
    text-align: left;
    font-weight: 700;
    margin-bottom: 6px;
  }

  th,
  td {
    padding: 5px 8px;
    text-align: right;
    border-bottom: 1px solid var(--bd-line);
  }

  thead th {
    font-size: 0.8rem;
    font-weight: 600;
    color: var(--bd-ink-soft);
  }

  th[scope='row'],
  thead th:first-child {
    text-align: left;
  }

  .key {
    margin: 8px 0 0;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .swatch {
    display: inline-block;
    width: 10px;
    height: 10px;
    margin-right: 6px;
    border-radius: 2px;
    background: var(--bd-consumable);
  }

  .empty {
    color: var(--bd-ink-soft);
  }
</style>
