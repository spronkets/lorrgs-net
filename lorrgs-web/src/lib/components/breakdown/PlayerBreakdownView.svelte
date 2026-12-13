<script lang="ts">
  import type { PlayerBreakdown } from '../../models/PlayerBreakdown';
  import AbilityTable from './AbilityTable.svelte';
  import BreakdownOverview from './BreakdownOverview.svelte';
  import BuffPanel from './BuffPanel.svelte';
  import CastTimeline from './CastTimeline.svelte';
  import CharacterPanel from './CharacterPanel.svelte';
  import ConsumablesPanel from './ConsumablesPanel.svelte';
  import CooldownPanel from './CooldownPanel.svelte';
  import ResourcePanel from './ResourcePanel.svelte';
  import SurvivalPanel from './SurvivalPanel.svelte';
  import RaidAuditPanel from './RaidAuditPanel.svelte';

  interface Props {
    breakdown: PlayerBreakdown;
    duration: number;
    parsePercentile: number | null;
    healer: boolean;
    edition: string;
  }

  let { breakdown, duration, parsePercentile, healer, edition }: Props = $props();

  const TABS = [
    'Overview',
    'Timeline',
    'Abilities',
    'Resources',
    'Cooldowns',
    'Buffs and procs',
    'Survival',
    'Consumables',
    'Character',
    'Raid'
  ] as const;
  type Tab = (typeof TABS)[number];

  let tab = $state<Tab>('Overview');
  const tabId = (name: Tab) => `breakdown-tab-${name.toLowerCase().replaceAll(' ', '-')}`;

  function onKeydown(event: KeyboardEvent) {
    const step = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (!step) return;
    event.preventDefault();
    tab = TABS[(TABS.indexOf(tab) + step + TABS.length) % TABS.length];
    document.getElementById(tabId(tab))?.focus();
  }
</script>

<div class="breakdown">
  <div
    class="tabs"
    role="tablist"
    aria-label="Breakdown sections"
    tabindex="-1"
    onkeydown={onKeydown}
  >
    {#each TABS as name (name)}
      <button
        id={tabId(name)}
        type="button"
        role="tab"
        aria-selected={tab === name}
        aria-controls="breakdown-panel"
        tabindex={tab === name ? 0 : -1}
        class={{ active: tab === name }}
        onclick={() => (tab = name)}
      >
        {name}
      </button>
    {/each}
  </div>

  <div id="breakdown-panel" class="panel-body" role="tabpanel" aria-labelledby={tabId(tab)}>
    {#if tab === 'Overview'}
      <BreakdownOverview {breakdown} {duration} {parsePercentile} {healer} />
    {:else if tab === 'Timeline'}
      <CastTimeline {breakdown} {duration} />
    {:else if tab === 'Abilities'}
      <AbilityTable abilities={breakdown.abilities} {edition} {healer} />
    {:else if tab === 'Resources'}
      <ResourcePanel
        resources={breakdown.resources}
        consumables={breakdown.consumables.inFight}
        {duration}
      />
    {:else if tab === 'Cooldowns'}
      <CooldownPanel cooldowns={breakdown.cooldowns} {duration} />
    {:else if tab === 'Buffs and procs'}
      <BuffPanel buffs={breakdown.buffs} {duration} />
    {:else if tab === 'Consumables'}
      <ConsumablesPanel
        consumables={breakdown.consumables}
        hasCharacter={breakdown.character !== null}
      />
    {:else if tab === 'Survival'}
      <SurvivalPanel survival={breakdown.survival} />
    {:else if tab === 'Character'}
      <CharacterPanel character={breakdown.character} {edition} />
    {:else}
      <RaidAuditPanel
        rows={breakdown.raidAudit ?? []}
        mechanics={breakdown.raidMechanics}
        {edition}
      />
    {/if}
  </div>
</div>

<style>
  /* Category colours: the first four slots of a colour-blind-safe palette, stepped for each theme. */
  .breakdown {
    --bd-ink: var(--main-text, #1c1332);
    --bd-ink-strong: var(--title-color, #1b1034);
    --bd-ink-soft: var(--subtitle-color, #523e7f);
    --bd-series: #257de0;
    --bd-proc: #257de0;
    --bd-cooldown: #f47230;
    --bd-external: #00b894;
    --bd-consumable: #f2a600;
    --bd-line: rgba(31, 19, 58, 0.12);
    --bd-panel: rgba(36, 32, 45, 0.05);
    --bd-grid: rgba(36, 32, 45, 0.1);
  }

  :global(.theme-dark) .breakdown {
    --bd-series: #338ced;
    --bd-proc: #338ced;
    --bd-cooldown: #e76624;
    --bd-external: #00a888;
    --bd-consumable: #d28e05;
    --bd-line: rgba(224, 213, 248, 0.14);
    --bd-panel: rgba(229, 225, 236, 0.06);
    --bd-grid: rgba(229, 225, 236, 0.1);
  }

  .tabs {
    display: flex;
    gap: 4px;
    overflow-x: auto;
    border-bottom: 1px solid var(--bd-line);
    margin-bottom: 18px;
  }

  .tabs button {
    flex: none;
    min-height: 40px;
    padding: 8px 14px;
    border: none;
    border-bottom: 3px solid transparent;
    background: none;
    color: var(--bd-ink-soft);
    font: inherit;
    cursor: pointer;
  }

  .tabs button:hover {
    color: var(--bd-ink-strong);
  }

  .tabs button.active {
    border-bottom-color: var(--bd-series);
    color: var(--bd-ink-strong);
    font-weight: 700;
  }

  .tabs button:focus-visible {
    outline: 2px solid var(--bd-series);
    outline-offset: -2px;
  }
</style>
