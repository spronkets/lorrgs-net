<script lang="ts">
  import { breakdownChecks, formatAmount, formatClock } from '../../breakdownUtils';
  import type { PlayerBreakdown } from '../../models/PlayerBreakdown';
  import FightChart from './FightChart.svelte';

  interface Props {
    breakdown: PlayerBreakdown;
    duration: number;
    parsePercentile: number | null;
    healer: boolean;
  }

  let { breakdown, duration, parsePercentile, healer }: Props = $props();

  const unit = $derived(healer ? 'HPS' : 'DPS');
  const total = $derived(breakdown.throughput.reduce((sum, bucket) => sum + bucket.amount, 0));
  const cooldownBuffs = $derived(breakdown.buffs.filter((buff) => buff.category === 'Cooldown'));
  const checks = $derived(breakdownChecks(breakdown));
  const tiles = $derived(
    [
      { label: healer ? 'Healing' : 'Damage', value: formatAmount(total) },
      { label: unit, value: formatAmount(total / Math.max(duration, 1)) },
      parsePercentile != null ? { label: 'Parse', value: String(parsePercentile) } : null,
      { label: 'Casts per minute', value: breakdown.activity.castsPerMinute.toFixed(1) },
      {
        label: 'Active time (estimate)',
        value: `${Math.round(breakdown.activity.activeTimePercent)}%`
      },
      breakdown.character
        ? { label: 'Item level', value: breakdown.character.averageItemLevel.toFixed(1) }
        : null
    ].filter((tile) => tile !== null)
  );
</script>

<div class="tiles">
  {#each tiles as tile (tile.label)}
    <div class="tile">
      <span class="tile-value">{tile.value}</span>
      <span class="tile-label">{tile.label}</span>
    </div>
  {/each}
</div>

{#if checks.length}
  <section class="checks" aria-label="Things to check">
    <h4>Worth a look</h4>
    <ul>
      {#each checks as check (check.text)}
        <li class={['check', `check-${check.tone}`]}>{check.text}</li>
      {/each}
    </ul>
  </section>
{/if}

<section aria-label={`${unit} over the fight`}>
  <h4>{unit} over the fight</h4>
  <FightChart
    label={`${unit} in five-second slices across the fight`}
    {duration}
    yLabel={unit}
    series={[
      {
        label: unit,
        color: 'var(--bd-series)',
        fill: true,
        stepped: true,
        points: breakdown.throughput.map((bucket) => ({
          x: bucket.startSeconds,
          y: bucket.perSecond
        }))
      }
    ]}
    bands={cooldownBuffs.flatMap((buff) =>
      buff.windows.map((window) => ({ ...window, color: 'var(--bd-cooldown)' }))
    )}
    markers={breakdown.consumables.inFight.flatMap((use) =>
      use.useSeconds.map((at) => ({ at, color: 'var(--bd-consumable)' }))
    )}
  />
  <p class="chart-key">
    {#if cooldownBuffs.length}
      <span class="key">
        <i class="swatch swatch-cooldown"></i>Shaded: {cooldownBuffs
          .map((buff) => buff.ability)
          .join(', ')}
      </span>
    {/if}
    {#if breakdown.consumables.inFight.length}
      <span class="key">
        <i class="swatch swatch-consumable"></i>Dashed: {breakdown.consumables.inFight
          .map((use) => `${use.ability} at ${use.useSeconds.map(formatClock).join(', ')}`)
          .join('; ')}
      </span>
    {/if}
  </p>
</section>

<style>
  .tiles {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
    gap: 10px;
    margin-bottom: 18px;
  }

  .tile {
    display: grid;
    gap: 2px;
    padding: 12px 14px;
    border: 1px solid var(--bd-line);
    border-radius: 10px;
    background: var(--bd-panel);
  }

  .tile-value {
    font-size: 1.5rem;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    color: var(--bd-ink-strong);
  }

  .tile-label {
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .checks ul {
    display: grid;
    gap: 6px;
    margin: 0 0 18px;
    padding: 0;
    list-style: none;
  }

  .check {
    padding: 6px 10px;
    border-left: 3px solid var(--bd-series);
    background: var(--bd-panel);
    border-radius: 0 6px 6px 0;
  }

  .check-warn {
    border-left-color: var(--bd-cooldown);
  }

  .chart-key {
    display: flex;
    flex-wrap: wrap;
    gap: 6px 18px;
    margin: 8px 0 0;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .key {
    display: inline-flex;
    align-items: baseline;
    gap: 6px;
  }

  .swatch {
    display: inline-block;
    width: 10px;
    height: 10px;
    border-radius: 2px;
  }

  .swatch-cooldown {
    background: var(--bd-cooldown);
  }

  .swatch-consumable {
    background: var(--bd-consumable);
  }

  h4 {
    margin: 0 0 8px;
  }
</style>
