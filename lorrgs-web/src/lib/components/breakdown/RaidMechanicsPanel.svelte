<script lang="ts">
  import { formatAmount, formatClock } from '../../breakdownUtils';
  import type { RaidMechanics } from '../../models/PlayerBreakdown';
  import { deathCutoff } from '../../raidReview';
  import DeathLimitSelect from './DeathLimitSelect.svelte';

  interface Props {
    mechanics: RaidMechanics;
    /** 0 counts the whole fight; n leaves out what happened after the raid's nth death. */
    deathLimit?: number;
    /** Whether this panel shows its own death limit control (the Raid tab shows a shared one). */
    showLimit?: boolean;
  }

  let { mechanics, deathLimit = $bindable(0), showLimit = true }: Props = $props();

  const cutoff = $derived(deathCutoff(mechanics, deathLimit));
  const within = <T extends { seconds: number }>(items: T[]) =>
    items.filter((item) => item.seconds <= cutoff);

  interface Line {
    player: string;
    className: string | null;
    count: number;
    amount: number;
  }

  /** Per-player totals, largest first. */
  function byPlayer(
    items: { player: string; className: string | null; amount?: number }[]
  ): Line[] {
    const lines: Record<string, Line> = {};
    for (const item of items) {
      const line = (lines[item.player] ??= {
        player: item.player,
        className: item.className,
        count: 0,
        amount: 0
      });
      line.count++;
      line.amount += item.amount ?? 0;
    }
    return Object.values(lines).sort((a, b) => b.amount - a.amount || b.count - a.count);
  }

  const classSlug = (className: string | null) =>
    (className ?? '').toLowerCase().replaceAll(' ', '-');

  interface Finding {
    id: string;
    summary: string;
    bad: boolean;
    tip: string | null;
    unit: string;
    lines: Line[];
    events: string[];
  }

  const findings = $derived.by((): Finding[] => {
    const result: Finding[] = [];
    const potions = within(mechanics.consumables).filter((use) => use.kind !== 'Healthstone');
    const stones = within(mechanics.consumables).filter((use) => use.kind === 'Healthstone');
    result.push({
      id: 'potions',
      summary: `Used ${potions.length} potions and runes.`,
      bad: false,
      tip: null,
      unit: 'Uses',
      lines: byPlayer(potions),
      events: potions.map((use) => `${formatClock(use.seconds)} ${use.player} used ${use.ability}`)
    });
    result.push({
      id: 'healthstones',
      summary: `Used healthstones ${stones.length} times.`,
      bad: false,
      tip: null,
      unit: 'Uses',
      lines: byPlayer(stones),
      events: stones.map((use) => `${formatClock(use.seconds)} ${use.player} used ${use.ability}`)
    });
    const deaths = within(mechanics.deaths);
    const killers: Record<string, number> = {};
    for (const death of deaths) {
      const name = death.killingAbility ?? 'unknown causes';
      killers[name] = (killers[name] ?? 0) + 1;
    }
    result.push({
      id: 'deaths',
      summary: deaths.length
        ? `Died ${deaths.length} times: ${Object.entries(killers)
            .map(([name, count]) => `${name} ×${count}`)
            .join(', ')}.`
        : 'Nobody died.',
      bad: deaths.length > 0,
      tip: null,
      unit: 'Deaths',
      lines: byPlayer(deaths),
      events: deaths.map(
        (death) =>
          `${formatClock(death.seconds)} ${death.player} died${death.killingAbility ? ` to ${death.killingAbility}` : ''}`
      )
    });
    for (const rule of mechanics.rules) {
      const hits = within(rule.hits);
      const total = formatAmount(hits.reduce((sum, hit) => sum + hit.amount, 0));
      const who =
        rule.kind === 'avoidable-unless-role' ? `Non-${rule.role ?? 'tank'}s were` : 'Players were';
      result.push({
        id: `rule-${rule.ability}`,
        summary:
          rule.kind === 'soak'
            ? `Soaked ${rule.ability} ${hits.length} times, taking ${total} for the raid.`
            : `${who} hit by ${rule.ability} ${hits.length} times, taking ${total} avoidable damage.`,
        bad: rule.kind !== 'soak' && hits.length > 0,
        tip: rule.tip,
        unit: 'Hits',
        lines: byPlayer(hits),
        events: hits.map(
          (hit) =>
            `${formatClock(hit.seconds)} ${hit.player} hit by ${rule.ability} (${formatAmount(hit.amount)})`
        )
      });
    }
    return result;
  });
</script>

<section class="mechanics" aria-label="Raid mechanics">
  <div class="head">
    <h4>Mechanics</h4>
    {#if showLimit}<DeathLimitSelect deaths={mechanics.deaths} bind:value={deathLimit} />{/if}
  </div>
  {#if !mechanics.rules.length}
    <p class="hint">
      This fight has no avoidable or soak rules; deaths and consumables are still listed.
    </p>
  {/if}
  {#each findings as finding (finding.id)}
    <details>
      <summary class={{ bad: finding.bad }}>{finding.summary}</summary>
      {#if finding.tip}<p class="hint">{finding.tip}</p>{/if}
      {#if finding.lines.length}
        <div class="detail">
          <table>
            <thead>
              <tr>
                <th scope="col">Player</th><th scope="col">{finding.unit}</th><th scope="col">
                  Damage
                </th>
              </tr>
            </thead>
            <tbody>
              {#each finding.lines as line (line.player)}
                <tr>
                  <th scope="row" class={['class-name', classSlug(line.className)]}>
                    {line.player}
                  </th>
                  <td>{`${line.count}`}</td>
                  <td>{line.amount ? formatAmount(line.amount) : '–'}</td>
                </tr>
              {/each}
            </tbody>
          </table>
          <ol class="events" aria-label="Events">
            {#each finding.events as event, index (index)}<li>{event}</li>{/each}
          </ol>
        </div>
      {:else}
        <p class="hint">None.</p>
      {/if}
    </details>
  {/each}
  {#if mechanics.tanks.length}
    <p class="hint">{`Tanks this fight: ${mechanics.tanks.join(', ')}.`}</p>
  {/if}
</section>

<style>
  .head {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
  }

  h4 {
    margin: 0 0 8px;
  }

  details {
    border-bottom: 1px solid var(--bd-line);
    padding: 6px 0;
  }

  summary {
    cursor: pointer;
  }

  summary.bad {
    color: var(--bd-cooldown);
    font-weight: 600;
  }

  .detail {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 280px), 1fr));
    gap: 16px;
    margin-top: 8px;
  }

  table {
    border-collapse: collapse;
    font-variant-numeric: tabular-nums;
  }

  th,
  td {
    padding: 4px 10px;
    text-align: right;
    border-bottom: 1px solid var(--bd-line);
  }

  th[scope='row'],
  thead th:first-child {
    text-align: left;
  }

  .events {
    margin: 0;
    padding-left: 0;
    list-style: none;
    max-height: 240px;
    overflow-y: auto;
    font-size: 0.85rem;
    font-variant-numeric: tabular-nums;
  }

  .hint {
    margin: 4px 0;
    color: var(--bd-ink-soft);
  }
</style>
