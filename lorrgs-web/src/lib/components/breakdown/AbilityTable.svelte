<script lang="ts">
  import { formatAmount, wowheadSpellUrl } from '../../breakdownUtils';
  import type { AbilityBreakdown } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';

  interface Props {
    abilities: AbilityBreakdown[];
    edition: string;
    healer: boolean;
  }

  let { abilities, edition, healer }: Props = $props();

  const topShare = $derived(Math.max(...abilities.map((ability) => ability.sharePercent), 1));
  const fixed = (value: number | null, digits = 1) => (value == null ? '–' : value.toFixed(digits));
</script>

<div class="scroll">
  <table>
    <thead>
      <tr>
        <th scope="col">Ability</th>
        <th scope="col">Casts</th>
        <th scope="col">Per min</th>
        <th scope="col">Typical gap</th>
        <th scope="col">{healer ? 'Healing' : 'Damage'}</th>
        <th scope="col" class="share-col">Share</th>
        <th scope="col">Hits</th>
        <th scope="col">Crit</th>
        <th scope="col">Avg hit</th>
      </tr>
    </thead>
    <tbody>
      {#each abilities as ability (ability.ability)}
        <tr>
          <th scope="row">
            <a
              href={wowheadSpellUrl(edition, ability.spellIds[0])}
              target="_blank"
              rel="noreferrer"
            >
              {#if spellIconUrl(ability.icon)}<img src={spellIconUrl(ability.icon)} alt="" />{/if}
              {ability.ability}
            </a>
          </th>
          <td>{ability.casts || '–'}</td>
          <td>{ability.casts ? ability.castsPerMinute.toFixed(1) : '–'}</td>
          <td>
            {ability.medianGapSeconds == null ? '–' : `${ability.medianGapSeconds.toFixed(1)} s`}
          </td>
          <td>{ability.amount ? formatAmount(ability.amount) : '–'}</td>
          <td class="share-col">
            <span class="share">
              <span class="bar" style:width={`${(ability.sharePercent / topShare) * 100}%`}></span>
              <span class="value">{ability.sharePercent.toFixed(1)}%</span>
            </span>
          </td>
          <td>{ability.hits || '–'}</td>
          <td>{ability.critPercent == null ? '–' : `${fixed(ability.critPercent)}%`}</td>
          <td>{ability.averageHit == null ? '–' : formatAmount(ability.averageHit)}</td>
        </tr>
      {/each}
    </tbody>
  </table>
</div>
<p class="note">
  Ranks and spell ids of the same ability are merged. "Typical gap" is the median time between
  casts.
</p>

<style>
  .scroll {
    overflow-x: auto;
  }

  table {
    width: 100%;
    border-collapse: collapse;
    font-variant-numeric: tabular-nums;
  }

  th,
  td {
    padding: 6px 10px;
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
  thead th:first-child {
    text-align: left;
  }

  th[scope='row'] a {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    color: var(--bd-ink-strong);
    text-decoration: none;
    font-weight: 600;
  }

  th[scope='row'] a:hover {
    text-decoration: underline;
  }

  img {
    width: 22px;
    height: 22px;
    border-radius: 4px;
  }

  .share-col {
    min-width: 160px;
  }

  .share {
    display: grid;
    grid-template-columns: minmax(0, 1fr) 54px;
    align-items: center;
    gap: 8px;
  }

  .bar {
    height: 10px;
    min-width: 2px;
    border-radius: 0 3px 3px 0;
    background: var(--bd-series);
  }

  .note {
    margin: 8px 0 0;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }
</style>
