<script lang="ts">
  import { formatAmount, formatClock } from '../../breakdownUtils';
  import type { PlayerReview } from '../../raidReview';

  interface Props {
    reviews: PlayerReview[];
  }

  let { reviews }: Props = $props();

  const classSlug = (className: string | null) =>
    (className ?? '').toLowerCase().replaceAll(' ', '-');
  const grade = (score: number) => (score >= 90 ? 'good' : score >= 60 ? 'fair' : 'poor');
</script>

<!-- One card per player, lowest score first. -->
{#if !reviews.length}
  <p class="hint">No players to review in this fight.</p>
{:else}
  <p class="hint">
    Scores: mechanics start at 100 and lose 30 per death and 5 per avoidable hit; preparation is the
    share of checks passed. The total is their mean.
  </p>
  <ul class="cards" aria-label="Players">
    {#each reviews as review (review.player)}
      <li class="card" aria-label={review.player}>
        <header>
          <span class={['class-name', 'name', classSlug(review.className)]}>{review.player}</span>
          {#if review.tank}<span class="tag">Tank</span>{/if}
          <span class={['score', grade(review.score)]} title="Score">{`${review.score}`}</span>
        </header>
        <dl>
          <dt>Mechanics</dt>
          <dd class={grade(review.mechanics)}>{`${review.mechanics}`}</dd>
          <dt>Preparation</dt>
          <dd class={review.preparation === null ? '' : grade(review.preparation)}>
            {review.preparation === null ? '–' : `${review.preparation}`}
          </dd>
          <dt>Deaths</dt>
          <dd>
            {review.deaths.length
              ? review.deaths
                  .map(
                    (death) =>
                      `${formatClock(death.seconds)}${death.killingAbility ? ` ${death.killingAbility}` : ''}`
                  )
                  .join(', ')
              : 'None'}
          </dd>
          <dt>Avoidable hits</dt>
          <dd>
            {review.avoidableHits
              ? `${review.avoidableHits} (${formatAmount(review.avoidableDamage)})`
              : 'None'}
          </dd>
          {#if review.soaks}<dt>Soaks</dt>
            <dd>{`${review.soaks}`}</dd>{/if}
          <dt>Potions</dt>
          <dd>{`${review.potions}`}</dd>
          <dt>Healthstones</dt>
          <dd>{`${review.healthstones}`}</dd>
        </dl>
        {#if review.checks.length}
          <ul class="checks" aria-label="Preparation checks">
            {#each review.checks as check (check.label)}
              <li class={{ gap: !check.ok }}>{check.label}</li>
            {/each}
          </ul>
        {/if}
      </li>
    {/each}
  </ul>
{/if}

<style>
  .cards {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(min(100%, 240px), 1fr));
    gap: 12px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .card {
    border: 1px solid var(--bd-line);
    border-radius: 6px;
    padding: 10px 12px;
  }

  header {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 6px;
  }

  .name {
    font-weight: 600;
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .tag {
    font-size: 0.75rem;
    color: var(--bd-ink-soft);
  }

  .score {
    font-size: 1.3rem;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
  }

  .good {
    color: var(--bd-ink-strong);
  }

  .fair {
    color: var(--bd-ink);
  }

  .poor,
  .gap {
    color: var(--bd-cooldown);
    font-weight: 600;
  }

  dl {
    display: grid;
    grid-template-columns: auto 1fr;
    gap: 2px 10px;
    margin: 0;
    font-size: 0.85rem;
    font-variant-numeric: tabular-nums;
  }

  dt {
    color: var(--bd-ink-soft);
  }

  dd {
    margin: 0;
    text-align: right;
  }

  .checks {
    margin: 8px 0 0;
    padding: 0;
    list-style: none;
    font-size: 0.8rem;
  }

  .hint {
    margin: 4px 0 10px;
    color: var(--bd-ink-soft);
  }
</style>
