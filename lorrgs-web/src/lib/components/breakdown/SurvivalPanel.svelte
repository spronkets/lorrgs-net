<script lang="ts">
  import { formatAmount, formatClock } from '../../breakdownUtils';
  import type { SurvivalBreakdown } from '../../models/PlayerBreakdown';

  interface Props {
    survival: SurvivalBreakdown | null | undefined;
  }

  let { survival }: Props = $props();

  /** Rule-based figures only apply where the fight has rules (or a rule for every fight, like falling, was hit). */
  const rules = $derived(
    !!survival &&
      (survival.encounterRules !== false ||
        survival.damageTakenByAbility.some((row) => row.rule !== null))
  );

  const RULE_LABELS = {
    avoidable: 'Avoidable',
    'avoidable-unless-role': 'Avoidable for your role',
    soak: 'Soak'
  };
</script>

{#if !survival}
  <p class="empty">This log has no damage taken, deaths or defensives for the player.</p>
{:else}
  <dl class="stats">
    <div>
      <dt>Damage taken</dt>
      <dd>{formatAmount(survival.damageTaken)}</dd>
    </div>
    <div>
      <dt>Healing received</dt>
      <dd>{formatAmount(survival.healingReceived)}</dd>
    </div>
    {#if rules}
      <div class={{ bad: survival.avoidableHits > 0 }}>
        <dt>Avoidable damage</dt>
        <dd>{`${formatAmount(survival.avoidableDamage)} (${survival.avoidableHits} hits)`}</dd>
      </div>
    {/if}
    {#if rules || survival.damageTakenForOthers > 0}
      <div>
        <dt>Taken for others</dt>
        <dd>{formatAmount(survival.damageTakenForOthers)}</dd>
      </div>
    {/if}
    <div class={{ bad: survival.deaths.length > 0 }}>
      <dt>Deaths</dt>
      <dd>{`${survival.deaths.length}`}</dd>
    </div>
  </dl>

  {#each survival.deaths as death, index (index)}
    <section class="death" aria-label={`Death at ${formatClock(death.seconds)}`}>
      <h4>
        {`Died at ${formatClock(death.seconds)}${death.killingAbility ? ` to ${death.killingAbility}` : ''}${death.killer ? ` (${death.killer})` : ''}`}
      </h4>
      <p class="hint">
        {death.defensivesAvailable.length
          ? `Defensives still available: ${death.defensivesAvailable.join(', ')}.`
          : 'No known defensive was available.'}
        {death.externalsActive.length
          ? ` Active on them: ${death.externalsActive.join(', ')}.`
          : ''}
      </p>
      {#if death.events.length}
        <table>
          <caption>The last seconds</caption>
          <thead>
            <tr>
              <th scope="col">Time</th><th scope="col">Ability</th><th scope="col">Source</th><th
                scope="col"
              >
                Amount
              </th><th scope="col">Health</th>
            </tr>
          </thead>
          <tbody>
            {#each death.events as event, eventIndex (eventIndex)}
              <tr class={event.kind}>
                <td>{formatClock(event.seconds)}</td>
                <th scope="row">{event.ability}</th>
                <td>{event.source ?? '–'}</td>
                <td>{`${event.kind === 'heal' ? '+' : '−'}${formatAmount(event.amount)}`}</td>
                <td>
                  {event.healthPercent === null ? '–' : `${Math.round(event.healthPercent)}%`}
                </td>
              </tr>
            {/each}
          </tbody>
        </table>
      {/if}
    </section>
  {/each}

  <section aria-label="Damage taken by ability">
    <h4>Damage taken by ability</h4>
    {#if !rules}
      <p class="hint">This fight has no avoidable or soak rules, so hits are not marked.</p>
    {/if}
    {#if survival.damageTakenByAbility.length}
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th scope="col">Ability</th><th scope="col">Source</th><th scope="col">Hits</th><th
                scope="col"
              >
                Damage
              </th><th scope="col">Absorbed</th>{#if rules}<th scope="col">Rule</th>{/if}
            </tr>
          </thead>
          <tbody>
            {#each survival.damageTakenByAbility as row (`${row.spellId}-${row.source}`)}
              <tr class={row.rule ?? ''}>
                <th scope="row">{row.ability}</th>
                <td>{row.source}</td>
                <td>{`${row.hits}`}</td>
                <td>{formatAmount(row.amount)}</td>
                <td>{row.absorbed ? formatAmount(row.absorbed) : '–'}</td>
                {#if rules}<td title={row.tip ?? undefined}>
                    {row.rule ? RULE_LABELS[row.rule] : ''}
                  </td>{/if}
              </tr>
              {#if row.tip}
                <tr class="tip"><td colspan="6">{row.tip}</td></tr>
              {/if}
            {/each}
          </tbody>
        </table>
      </div>
    {:else}
      <p class="empty">No damage taken.</p>
    {/if}
  </section>

  <div class="columns">
    {#each [{ title: 'Defensives used', uses: survival.defensives, who: '' }, { title: 'Externals received', uses: survival.externalsReceived, who: 'from' }, { title: 'Externals given', uses: survival.externalsGiven, who: 'on' }] as group (group.title)}
      <section aria-label={group.title}>
        <h4>{group.title}</h4>
        {#if group.uses.length}
          <ul class="uses">
            {#each group.uses as use, index (index)}
              <li>
                <span>{use.ability}</span><small>
                  {`${formatClock(use.seconds)}${'player' in use && group.who ? ` · ${group.who} ${use.player}` : ''}`}
                </small>
              </li>
            {/each}
          </ul>
        {:else}
          <p class="empty">None.</p>
        {/if}
      </section>
    {/each}
    <section aria-label="Healthstones and healing items">
      <h4>Healthstones and healing items</h4>
      {#if survival.healingItems.length}
        <ul class="uses">
          {#each survival.healingItems as use, index (index)}
            <li>
              <span>{use.ability}</span><small>
                {`${formatClock(use.seconds)} · ${use.kind}${use.healed ? ` · +${formatAmount(use.healed)}` : ''}${use.healthPercentBefore === null ? '' : ` at ${Math.round(use.healthPercentBefore)}% health`}`}
              </small>
            </li>
          {/each}
        </ul>
      {:else}
        <p class="empty">None used.</p>
      {/if}
    </section>
  </div>
{/if}

<style>
  .stats {
    display: flex;
    flex-wrap: wrap;
    gap: 12px;
    margin: 0 0 20px;
  }

  .stats div {
    padding: 8px 12px;
    border: 1px solid var(--bd-line);
    border-radius: 8px;
    background: var(--bd-panel);
  }

  .stats dt {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
  }

  .stats dd {
    margin: 0;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
  }

  .stats .bad {
    border-color: var(--bd-cooldown);
  }

  section + section,
  .death,
  .columns {
    margin-top: 20px;
  }

  h4 {
    margin: 0 0 8px;
  }

  .hint {
    margin: 0 0 8px;
    color: var(--bd-ink-soft);
  }

  .scroll {
    overflow-x: auto;
  }

  table {
    width: 100%;
    border-collapse: collapse;
    font-variant-numeric: tabular-nums;
  }

  caption {
    text-align: left;
    font-weight: 600;
    padding-bottom: 4px;
  }

  th,
  td {
    padding: 5px 10px;
    text-align: right;
    border-bottom: 1px solid var(--bd-line);
    white-space: nowrap;
  }

  thead th {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
    font-weight: 600;
  }

  th[scope='row'],
  thead th:nth-child(-n + 2) {
    text-align: left;
  }

  tr.avoidable th,
  tr.avoidable-unless-role th {
    color: var(--bd-cooldown);
  }

  tr.soak th,
  tr.heal td:nth-child(4) {
    color: var(--bd-external);
  }

  tr.tip td {
    text-align: left;
    white-space: normal;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .columns {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 240px), 1fr));
    gap: 20px;
  }

  .columns section + section {
    margin-top: 0;
  }

  .uses {
    display: grid;
    gap: 6px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .uses li {
    display: grid;
  }

  .uses small,
  .empty {
    color: var(--bd-ink-soft);
  }
</style>
