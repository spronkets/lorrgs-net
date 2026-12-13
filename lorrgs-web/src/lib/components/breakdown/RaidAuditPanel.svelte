<script lang="ts">
  import type { RaidAuditRow, RaidMechanics } from '../../models/PlayerBreakdown';
  import { deathCutoff, playerReviews, raidEvents } from '../../raidReview';
  import DeathLimitSelect from './DeathLimitSelect.svelte';
  import RaidMechanicsPanel from './RaidMechanicsPanel.svelte';
  import RaidPlayersPanel from './RaidPlayersPanel.svelte';
  import RaidTimelinePanel from './RaidTimelinePanel.svelte';

  interface Props {
    rows: RaidAuditRow[];
    mechanics?: RaidMechanics | null;
    edition: string;
  }

  let { rows, mechanics = null, edition }: Props = $props();

  /** Editions with scrolls and runes: Era, Season of Discovery, WoW Forever, Anniversary and Hardcore. */
  const SCROLL_EDITIONS = ['era', 'classic_sod', 'forever', 'anniversary', 'hardcore'];
  const checksScrolls = $derived(
    SCROLL_EDITIONS.includes(edition.toLowerCase()) ||
      rows.some((row) => row.scrolls.length || row.runes.length)
  );
  const checksGems = $derived(rows.some((row) => row.emptySocketSlots != null));
  function gemText(row: RaidAuditRow): string {
    const empty = row.emptySocketSlots ?? [];
    return empty.length ? `${row.gems ?? 0} · empty: ${empty.join(', ')}` : `${row.gems ?? 0}`;
  }

  const checksWeapons = $derived(rows.some((row) => row.missingWeaponEnhancements !== null));
  const list = (values: string[]) => (values.length ? values.join(', ') : '–');

  /** Views of the fight; the death limit applies to all but Preparation. */
  const VIEWS = ['Mechanics', 'Players', 'Timeline', 'Preparation'] as const;
  let view = $state<(typeof VIEWS)[number]>('Mechanics');
  let deathLimit = $state(0);
  const cutoff = $derived(mechanics ? deathCutoff(mechanics, deathLimit) : Infinity);
  const reviews = $derived(mechanics ? playerReviews(mechanics, rows, cutoff) : []);
  const events = $derived(mechanics ? raidEvents(mechanics, cutoff) : []);
</script>

{#if mechanics}
  <div class="views">
    <div class="view-tabs" role="group" aria-label="Raid views">
      {#each VIEWS as name (name)}
        <button
          type="button"
          aria-pressed={view === name}
          class={{ active: view === name }}
          onclick={() => (view = name)}
        >
          {name}
        </button>
      {/each}
    </div>
    {#if view !== 'Preparation'}
      <DeathLimitSelect deaths={mechanics.deaths} bind:value={deathLimit} />
    {/if}
  </div>
  {#if view === 'Mechanics'}
    <RaidMechanicsPanel {mechanics} {deathLimit} showLimit={false} />
  {:else if view === 'Players'}
    <RaidPlayersPanel {reviews} />
  {:else if view === 'Timeline'}
    <RaidTimelinePanel {events} />
  {:else}
    <h4 class="prep">Preparation</h4>
    {@render preparation()}
  {/if}
{:else}
  {@render preparation()}
{/if}

<!-- Every raid member's preparation at the pull: gaps are marked. -->
{#snippet preparation()}
  {#if !rows.length}
    <p class="empty">This log has no pull information for the raid.</p>
  {:else}
    <div class="scroll">
      <table>
        <thead>
          <tr>
            <th scope="col">Player</th><th scope="col">Item level</th><th scope="col">
              Missing enchants
            </th>
            {#if checksWeapons}<th scope="col">Oil or stone</th>{/if}
            {#if checksGems}<th scope="col">Gems</th>{/if}
            <th scope="col">Flask or elixirs</th><th scope="col">Food</th>{#if checksScrolls}<th
                scope="col"
              >
                Scrolls
              </th><th scope="col">Runes</th>{/if}<th scope="col">Raid buffs</th>
          </tr>
        </thead>
        <tbody>
          {#each rows as row (row.sourceId)}
            {@const noFlask = !row.flasks.length && !row.elixirs.length}
            <tr>
              <th
                scope="row"
                class={['class-name', (row.className ?? '').toLowerCase().replaceAll(' ', '-')]}
              >
                {row.name}
              </th>
              <td>{row.averageItemLevel.toFixed(1)}</td>
              <td class={{ gap: row.missingEnchantSlots.length > 0 }}>
                {list(row.missingEnchantSlots)}
              </td>
              {#if checksWeapons}
                <td class={{ gap: (row.missingWeaponEnhancements ?? []).length > 0 }}>
                  {row.missingWeaponEnhancements === null
                    ? '–'
                    : row.missingWeaponEnhancements.length
                      ? `Missing: ${row.missingWeaponEnhancements.join(', ')}`
                      : 'Yes'}
                </td>
              {/if}
              {#if checksGems}
                <td class={{ gap: (row.emptySocketSlots ?? []).length > 0 }}>{gemText(row)}</td>
              {/if}
              <td class={{ gap: noFlask }}>
                {noFlask ? 'None' : list([...row.flasks, ...row.elixirs])}
              </td>
              <td class={{ gap: !row.food.length }}>{row.food.length ? list(row.food) : 'None'}</td>
              {#if checksScrolls}
                <td>{list(row.scrolls)}</td>
                <td>{list(row.runes)}</td>
              {/if}
              <td>{`${row.raidBuffs}`}</td>
            </tr>
          {/each}
        </tbody>
      </table>
    </div>
    <p class="note">
      Marked cells are gaps in preparation. Weapon oils and stones are checked in editions that have
      them.
    </p>
  {/if}
{/snippet}

<style>
  .views {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    margin-bottom: 12px;
  }

  .view-tabs {
    display: flex;
    gap: 4px;
  }

  .view-tabs button {
    border: 1px solid var(--bd-line);
    background: transparent;
    color: var(--bd-ink);
    border-radius: 999px;
    padding: 4px 12px;
    cursor: pointer;
  }

  .view-tabs button.active {
    background: var(--bd-panel);
    color: var(--bd-ink-strong);
    font-weight: 600;
  }

  .prep {
    margin: 0 0 8px;
  }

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
    padding: 5px 10px;
    text-align: left;
    border-bottom: 1px solid var(--bd-line);
    white-space: nowrap;
  }

  thead th {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
    font-weight: 600;
  }

  td.gap {
    color: var(--bd-cooldown);
    font-weight: 600;
  }

  .note,
  .empty {
    color: var(--bd-ink-soft);
  }
</style>
