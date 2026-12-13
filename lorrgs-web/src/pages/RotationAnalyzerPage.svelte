<script lang="ts">
  import { GENERIC_BOSS_PORTRAIT, getBossPortraitUrl } from '../lib/bossPortraits';
  import { formatClock, logEdition } from '../lib/breakdownUtils';
  import { slugifyBossName } from '../lib/raidCatalog';

  import Alert from '../lib/components/Alert.svelte';
  import BossSelector from '../lib/components/BossSelector.svelte';
  import Spinner from '../lib/components/Spinner.svelte';
  import PlayerBreakdownView from '../lib/components/breakdown/PlayerBreakdownView.svelte';
  import AnalyzerLinks from '../lib/components/analyzers/AnalyzerLinks.svelte';
  import type { AnalyzedFight } from '../lib/analyzerLinks';

  import { onMount } from 'svelte';
  import * as API from '../lib/api';

  export let edition = 'retail';

  let reportCode = '';
  let lookup = null;
  let selectedFightId = '';
  let selectedSourceId = '';
  let parsePercentile = '';
  let itemLevel = '';

  let loadingLookup = false;
  let loadingAnalysis = false;
  let error = '';
  let analysis = null;
  async function initializeFromQuery() {
    const params = new URLSearchParams(window.location.search);
    const queryReportCode = String(params.get('reportCode') || '').trim();
    const queryFightId = String(params.get('fightId') || '').trim();
    const querySourceId = String(params.get('sourceId') || '').trim();
    const queryPlayerName = String(params.get('playerName') || '').trim();
    const queryPercentile = String(params.get('parsePercentile') || '').trim();
    const queryItemLevel = String(params.get('itemLevel') || '').trim();
    const shouldAutoAnalyze = String(params.get('autoAnalyze') || '').trim() === '1';

    if (!queryReportCode) {
      return;
    }

    reportCode = queryReportCode;

    if (queryPercentile) {
      parsePercentile = queryPercentile;
    }

    if (queryItemLevel) {
      itemLevel = queryItemLevel;
    }

    await runLookup();

    const hasFight = fights.some((fight) => String(fight.id) === queryFightId);
    if (queryFightId && hasFight) {
      selectedFightId = queryFightId;
    }

    const hasSource = players.some((player) => String(player.id) === querySourceId);
    if (querySourceId && hasSource) {
      selectedSourceId = querySourceId;
    } else if (queryPlayerName) {
      const matchingPlayers = players.filter(
        (player) => player.name?.toLowerCase() === queryPlayerName.toLowerCase()
      );
      if (matchingPlayers.length === 1) {
        selectedSourceId = String(matchingPlayers[0].id);
      } else {
        selectedSourceId = '';
        error = `Could not uniquely resolve ${queryPlayerName} in this report. Select the player manually.`;
        console.warn('Rotation player lookup did not resolve a unique actor', {
          reportCode: queryReportCode,
          playerName: queryPlayerName,
          matchCount: matchingPlayers.length
        });
        return;
      }
    } else if (querySourceId && !hasSource) {
      selectedSourceId = '';
      error = 'The linked player was not found in this report. Select the player manually.';
      console.warn('Rotation source ID was not found in report', {
        reportCode: queryReportCode,
        sourceId: querySourceId
      });
      return;
    }

    if (shouldAutoAnalyze && selectedSourceId) {
      await runAnalysis();
    }
  }

  async function runLookup() {
    if (!reportCode.trim()) {
      error = 'Enter a Warcraft Logs report code first.';
      return;
    }

    loadingLookup = true;
    error = '';
    analysis = null;

    try {
      lookup = await API.lookupReport(reportCode.trim());
      const fights = lookup?.reportData?.report?.fights || [];
      const players = lookup?.reportData?.report?.masterData?.actors || [];

      selectedFightId = fights.length ? String(fights[0].id) : '';
      selectedSourceId = players.length ? String(players[0].id) : '';
    } catch (err: unknown) {
      error = err instanceof Error ? err.message : 'Failed to lookup report';
      lookup = null;
    } finally {
      loadingLookup = false;
    }
  }

  async function runAnalysis() {
    if (!reportCode.trim()) {
      error = 'Enter a Warcraft Logs report code first.';
      return;
    }

    if (!selectedSourceId) {
      error = 'Select a player to analyze.';
      return;
    }

    loadingAnalysis = true;
    error = '';
    const fight: AnalyzedFight = {
      reportCode: reportCode.trim(),
      fightId: selectedFightId ? Number(selectedFightId) : null,
      sourceId: Number(selectedSourceId)
    };

    try {
      analyzedFight = fight;
      analysis = await API.analyzeRotation({
        reportCode: reportCode.trim(),
        fightId: selectedFightId ? Number(selectedFightId) : null,
        sourceId: Number(selectedSourceId),
        parsePercentile: parsePercentile ? Number(parsePercentile) : null,
        itemLevel: itemLevel ? Number(itemLevel) : null,
        autoResolveParsePercentile: true,
        eventLimit: 5000,
        includeBreakdown: true,
        edition
      });
    } catch (err: unknown) {
      error = err instanceof Error ? err.message : 'Failed to analyze rotation';
      analysis = null;
      analyzedFight = null;
    } finally {
      loadingAnalysis = false;
    }
  }

  /** The report, fight and player of the shown analysis, for links to other analyzers. */
  let analyzedFight: AnalyzedFight | null = null;

  // The game the log was recorded in decides talents and Wowhead links, not the edition selected in the app.
  $: gameEdition = logEdition(analysis?.breakdown?.character?.expansion, edition);
  $: fights = lookup?.reportData?.report?.fights || [];
  $: players = lookup?.reportData?.report?.masterData?.actors || [];
  $: fightOptions = fights.map((fight) => {
    const bossSlug = slugifyBossName(fight.name || '');
    const iconUrl = getBossPortraitUrl(bossSlug);
    return {
      slug: String(fight.id),
      name: `${fight.name} (ID ${fight.id})`,
      iconName: iconUrl === GENERIC_BOSS_PORTRAIT ? null : iconUrl
    };
  });

  onMount(() => {
    void initializeFromQuery();
  });
</script>

<div class="rotation-page">
  <h2>Rotation Analyzer</h2>
  <p class="subtitle">
    Works with any Warcraft Logs report across Retail, Classic, Era, Anniversary, and more.
  </p>

  <form
    class="panel analyzer-form"
    aria-label="Report, fight and player"
    onsubmit={(event) => {
      event.preventDefault();
      void runLookup();
    }}
  >
    <div class="form-field report-code">
      <label for="rotationanalyzerpage-field-1">Report Code</label>
      <div class="input-frame">
        <input
          id="rotationanalyzerpage-field-1"
          class="input"
          type="text"
          bind:value={reportCode}
          placeholder="e.g. abcDEF123xyz"
        />
      </div>
    </div>
    <button
      class={['button', 'form-action']}
      data-tone={lookup ? 'secondary' : 'primary'}
      data-outline={lookup ? 'true' : 'false'}
      data-size="small"
      type="submit"
      disabled={loadingLookup}
    >
      {#if loadingLookup}<Spinner inline />{/if}
      {loadingLookup ? 'Looking up...' : 'Lookup Report'}
    </button>

    {#if lookup}
      <div class="fight">
        <BossSelector
          label="Fight"
          bosses={fightOptions}
          bind:value={selectedFightId}
          placeholder="Select a fight..."
          fallback="skull"
        />
      </div>

      <label class="player">
        Player
        <select bind:value={selectedSourceId}>
          {#each players as player (player.id)}
            <option value={String(player.id)}>
              {player.name}{player.subType ? ` [${player.subType}]` : ''}
            </option>
          {/each}
        </select>
      </label>

      <button
        class={['button', 'form-action']}
        data-tone="primary"
        data-outline="false"
        data-size="small"
        type="button"
        onclick={runAnalysis}
        disabled={loadingAnalysis}
      >
        {#if loadingAnalysis}<Spinner inline />{/if}
        {loadingAnalysis ? 'Analyzing...' : 'Analyze Rotation'}
      </button>
    {/if}
  </form>

  {#if error}
    <Alert variant="error">{error}</Alert>
  {/if}

  {#if analysis}
    <section class="panel result" aria-label="Rotation analysis">
      <header class="result-header">
        <h3>{analysis.playerName}</h3>
        <p>
          {[analysis.breakdown?.character?.specName, analysis.specHint].filter(Boolean).join(' ')}
          {#if analysis.breakdown?.character?.race}{` · ${analysis.breakdown.character.race}`}{/if}
          {#if analysis.breakdown?.character?.faction}
            · <span
              class={[
                'faction-name',
                analysis.breakdown.character.faction === 'Horde' ? 'horde' : 'alliance'
              ]}
            >
              {analysis.breakdown.character.faction}
            </span>{/if}
          · {analysis.fightName} · {formatClock(analysis.fightDurationSeconds)}
        </p>
        {#if analyzedFight}<AnalyzerLinks fight={analyzedFight} edition={gameEdition} />{/if}
      </header>
      {#if analysis.breakdown}
        <PlayerBreakdownView
          breakdown={analysis.breakdown}
          duration={analysis.fightDurationSeconds}
          parsePercentile={analysis.parsePercentile ?? null}
          healer={analysis.roleHint === 'healer'}
          edition={gameEdition}
        />
      {:else}
        <p>The analysis came back without a breakdown. Try again.</p>
      {/if}
    </section>
  {/if}
</div>

<style lang="scss">
  @use '../lib/styles/selection-tokens' as selectionTokens;

  .rotation-page {
    @include selectionTokens.apply-selection-tokens;

    max-width: 1100px;
  }

  .subtitle {
    color: var(--subtitle-color, #523e7f);
    margin-top: -0.5rem;
    margin-bottom: 1rem;
  }

  .panel {
    border: 1px solid color-mix(in srgb, var(--main-text, #1c1332) 16%, transparent);
    background: color-mix(in srgb, var(--main-text, #1c1332) 4%, transparent);
    border-radius: 0.5rem;
    padding: 1rem;
    margin-bottom: 1rem;
    display: flex;
    flex-direction: column;
    gap: 0.8rem;
  }

  .result-header h3 {
    margin: 0;
  }

  .result-header p {
    margin: 2px 0 0;
    color: var(--subtitle-color, #523e7f);
  }

  /* Report code and its button, then fight, player and their button: buttons share a column and the fields' height. */
  .analyzer-form {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr) auto;
    align-items: end;
    gap: 14px 16px;
  }

  .report-code {
    grid-column: 1 / 3;
    margin: 0;
  }

  .fight,
  .player {
    min-width: 0;
  }

  .form-action {
    justify-content: center;
    min-width: 9.5rem;
    min-height: 44px;
    white-space: nowrap;
  }

  @media (max-width: 640px) {
    .analyzer-form {
      grid-template-columns: minmax(0, 1fr);
    }

    .report-code {
      grid-column: auto;
    }
  }

  label {
    @include selectionTokens.selection-label;

    display: flex;
    flex-direction: column;
    gap: 8px; /* as the fight picker's label */
  }

  select {
    @include selectionTokens.selection-dropdown;
  }
</style>
