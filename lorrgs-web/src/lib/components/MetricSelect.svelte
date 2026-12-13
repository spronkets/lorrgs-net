<script lang="ts">
  import { METRIC_LABELS, type RankingMetric } from '../rankingMetrics';

  interface Props {
    metrics: RankingMetric[];
    value: RankingMetric;
    onselect: (_metric: RankingMetric) => void;
  }

  let { metrics, value, onselect }: Props = $props();
</script>

<!-- Nothing to choose from: a role ranked by one metric shows no picker. -->
{#if metrics.length > 1}
  <div class="metric-select" role="group" aria-label="Ranking metric">
    {#each metrics as metric (metric)}
      <button
        type="button"
        class={['metric', `metric-${metric}`, { active: metric === value }]}
        aria-pressed={metric === value}
        onclick={() => onselect(metric)}
      >
        <span class="icon" aria-hidden="true">
          {metric === 'hps' ? '✚' : metric === 'bossdps' ? '☠' : '⚔'}
        </span>
        {METRIC_LABELS[metric]}
      </button>
    {/each}
  </div>
{/if}

<style>
  .metric-select {
    display: inline-flex;
    gap: 4px;
    padding: 3px;
    border: 1px solid var(--selection-border, rgba(127, 127, 127, 0.4));
    border-radius: 999px;
  }

  .metric {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    min-height: 32px;
    padding: 4px 12px;
    border: none;
    border-radius: 999px;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
    opacity: 0.7;
  }

  .metric:hover {
    opacity: 1;
  }

  .metric.active {
    opacity: 1;
    font-weight: 700;
    background: var(--selection-active-bg, rgba(127, 127, 127, 0.2));
  }

  .metric:focus-visible {
    outline: 2px solid currentColor;
    outline-offset: 1px;
  }

  .icon {
    font-size: 0.9em;
  }
</style>
