<script lang="ts">
  import { CalendarDays } from '@lucide/svelte';
  import { maska } from 'maska/svelte';
  import { killTimeMask } from '../killTimeMask';

  import Alert from './Alert.svelte';
  import { getRankingFilterError, toKillTimeInput, selectRankingReports } from '../rankingUtils';
  import type { RankingFilters } from '../models/rankings/RankingFilters';
  import type { RankingSort } from '../models/rankings/RankingSort';
  import type { RankingReport } from '../models/RankingReport';
  import type { SpecRankingData } from '../models/SpecRankingData';
  import RankingsTimeline from './RankingsTimeline.svelte';
  import TalentFilterMenu from './talents/TalentFilterMenu.svelte';
  import type { TalentFilter } from '../models/TalentTree';
  import {
    TALENT_URL_PARAM,
    formatTalentFilter,
    matchesTalents,
    parseTalentFilter
  } from '../talents/talentFilter';
  import { editionHasTalents } from '../talents/talentTrees';
  import { getClassSlugForSpec } from '../wowAssets';

  export let rankings: SpecRankingData | null = null;
  export let edition = '';
  export let linkedReport: RankingReport | null = null;
  export let bossIconName: string | undefined = undefined;
  export let bossName: string | undefined = undefined;
  export let initialFilters: RankingFilters | undefined = undefined;
  export let initialSort: RankingSort | undefined = undefined;
  export let loadingMore = false;
  export let loadMoreError = '';
  export let onLoadMore: (() => void) | undefined = undefined;

  let filters: RankingFilters = emptyFilters();
  let sort: RankingSort = 'rank';
  let talentFilter: TalentFilter = parseTalentFilter(
    new URLSearchParams(window.location.search).get(TALENT_URL_PARAM)
  );

  /** Keeps the talent filter in the shareable URL, as lorrgs does. */
  function setTalentFilter(next: TalentFilter) {
    talentFilter = next;
    const url = new URL(window.location.href);
    const value = formatTalentFilter(next);
    if (value) url.searchParams.set(TALENT_URL_PARAM, value);
    else url.searchParams.delete(TALENT_URL_PARAM);
    window.history.replaceState(window.history.state, '', url);
  }

  function emptyFilters(): RankingFilters {
    return { region: '', minDuration: '', maxDuration: '', fromDate: '', toDate: '' };
  }

  function resetFilters() {
    filters = emptyFilters();
    sort = 'rank';
    setTalentFilter({});
  }

  $: if (initialFilters || initialSort) {
    filters = initialFilters ? { ...initialFilters } : emptyFilters();
    sort = initialSort ?? 'rank';
  }

  $: apiReports = Array.isArray(rankings?.reports) ? rankings.reports : ([] as RankingReport[]);
  $: filterError = getRankingFilterError(filters);
  $: talentsShown = editionHasTalents(edition);
  $: rankedPlayer = apiReports[0]?.players?.[0];
  $: visibleReports = selectRankingReports(apiReports, filters, sort).filter(
    ({ report }) => !talentsShown || matchesTalents(report, talentFilter)
  );
  $: canLoadMore = typeof rankings?.nextOffset === 'number' && !!onLoadMore;
  $: narrowsLoadedRows =
    canLoadMore &&
    (sort !== 'rank' ||
      !!(
        filters.region ||
        filters.minDuration ||
        filters.maxDuration ||
        filters.fromDate ||
        filters.toDate ||
        (talentsShown && Object.keys(talentFilter).length)
      ));
</script>

<div class="rankings-list">
  <section class="analytics" aria-label="Ranking analytics">
    <div class="analytics-filters">
      <fieldset class="filter-group region-filter">
        <legend>Region</legend>
        {#each ['', 'us', 'eu', 'kr', 'tw', 'cn'] as region (region)}
          <button
            class={['button', ['rankings-list-button']]}
            data-tone={(filters.region === region) === true ||
            (filters.region === region) === 'true'
              ? 'primary'
              : 'secondary'}
            data-outline={!(
              (filters.region === region) === true || (filters.region === region) === 'true'
            )}
            data-size="small"
            type="button"
            aria-label={region ? `Region ${region.toUpperCase()}` : 'All regions'}
            aria-pressed={filters.region === region}
            onclick={() => (filters.region = region)}
          >
            {region ? region.toUpperCase() : 'All'}
          </button>
        {/each}
      </fieldset>
      <fieldset class="filter-group duration-filter">
        <legend>Kill time</legend>
        <div class="form-field">
          <div class="input-frame">
            <input
              id="rankingslist-field-1"
              class="input"
              aria-label="Minimum kill time"
              use:maska={killTimeMask}
              type="text"
              placeholder="m:ss"
              bind:value={filters.minDuration}
              onblur={() => (filters.minDuration = toKillTimeInput(filters.minDuration))}
            />
          </div>
        </div>
        <span aria-hidden="true">–</span>
        <div class="form-field">
          <div class="input-frame">
            <input
              id="rankingslist-field-2"
              class="input"
              aria-label="Maximum kill time"
              use:maska={killTimeMask}
              type="text"
              placeholder="m:ss"
              bind:value={filters.maxDuration}
              onblur={() => (filters.maxDuration = toKillTimeInput(filters.maxDuration))}
            />
          </div>
        </div>
      </fieldset>
      <fieldset class="filter-group date-filter">
        <legend>Date range</legend>
        <div class="form-field">
          <div class="input-frame with-control-icon date-control">
            <input
              id="rankingslist-field-3"
              class="input"
              aria-label="From date"
              type="date"
              bind:value={filters.fromDate}
            />
            <CalendarDays class="control-icon" size={16} aria-hidden="true" />
          </div>
        </div>
        <span aria-hidden="true">–</span>
        <div class="form-field">
          <div class="input-frame with-control-icon date-control">
            <input
              id="rankingslist-field-4"
              class="input"
              aria-label="To date"
              type="date"
              bind:value={filters.toDate}
            />
            <CalendarDays class="control-icon" size={16} aria-hidden="true" />
          </div>
        </div>
      </fieldset>
      {#if talentsShown && rankedPlayer?.specSlug}
        <TalentFilterMenu
          {edition}
          specSlug={rankedPlayer.specSlug}
          classSlug={getClassSlugForSpec(rankedPlayer.specSlug) ?? ''}
          reports={apiReports}
          filter={talentFilter}
          onchange={setTalentFilter}
        />
      {/if}
      <label>
        Sort by
        <select bind:value={sort}>
          <option value="rank">Original rank</option>
          <option value="performance">Performance (highest)</option>
          <option value="duration">Kill time (shortest)</option>
          <option value="date">Date (newest)</option>
        </select>
      </label>
      <button
        class={['button', ['rankings-list-button']]}
        data-tone="secondary"
        data-outline="true"
        data-size="small"
        type="button"
        onclick={resetFilters}
      >
        Reset filters
      </button>
    </div>
    {#if filterError}<Alert variant="error">{filterError}</Alert>{/if}
    {#if narrowsLoadedRows}
      <p class="loaded-scope-note">
        Filters and sorting apply to the {apiReports.length} rankings loaded so far.
      </p>
    {/if}
  </section>

  {#key `${edition}:${rankings?.specSlug}:${rankings?.bossSlug}:${rankings?.updated}`}
    <RankingsTimeline
      reports={visibleReports}
      {linkedReport}
      {edition}
      bossSlug={rankings?.bossSlug ?? ''}
      {bossIconName}
      {bossName}
      difficulty={rankings?.difficulty ?? ''}
      specSlug={rankings?.specSlug ?? ''}
      metric={rankings?.metric ?? ''}
      classId={apiReports[0]?.players?.[0]?.classId ?? 0}
    />
  {/key}

  {#if loadMoreError}<Alert variant="error">{loadMoreError}</Alert>{/if}
  {#if canLoadMore}
    <div class="load-more">
      <button
        class={['button', ['rankings-list-button']]}
        data-tone="secondary"
        data-outline="true"
        type="button"
        disabled={loadingMore}
        aria-busy={loadingMore}
        onclick={() => onLoadMore?.()}
      >
        {loadingMore ? 'Loading more rankings…' : 'Load more'}
      </button>
    </div>
  {/if}
</div>

<style lang="scss">
  @use '../styles/selection-tokens' as selectionTokens;

  .with-control-icon {
    position: relative;
  }
  .with-control-icon input {
    padding-right: 2rem;
  }
  .with-control-icon :global(.control-icon) {
    position: absolute;
    right: 0.65rem;
    top: 50%;
    transform: translateY(-50%);
    pointer-events: none;
    color: var(--select-text);
  }
  .date-control input {
    padding-right: 0.62rem;
  }
  .date-control input::-webkit-calendar-picker-indicator {
    position: absolute;
    right: 0.65rem;
    top: 50%;
    transform: translateY(-50%);
    opacity: 0;
    width: 16px;
    height: 16px;
    padding: 0;
    margin: 0;
    cursor: pointer;
  }
  @supports not selector(input::-webkit-calendar-picker-indicator) {
    .date-control :global(.control-icon) {
      display: none;
    }
  }
  .rankings-list {
    @include selectionTokens.apply-selection-tokens;
  }
  .load-more {
    display: flex;
    justify-content: center;
    margin-top: 12px;
  }
  .loaded-scope-note {
    margin: 6px 0 0;
    font-size: 0.85rem;
    opacity: 0.8;
  }

  @media (max-width: 600px) {
    .analytics .analytics-filters {
      display: grid;
      grid-template-columns: minmax(0, 1fr);
      gap: 8px;
    }
    .analytics .region-filter,
    .analytics .duration-filter {
      grid-column: 1 / -1;
    }
    .analytics .filter-group {
      gap: 6px;
    }
    .analytics .filter-group legend {
      margin-bottom: 5px;
    }
    .analytics .filter-group :global(button.rankings-list-button) {
      flex: 1;
      min-width: 34px;
      min-height: 44px;
    }
    .analytics .duration-filter > :global(.form-field) {
      flex: 1;
      width: 0;
      min-width: 0;
    }
    .analytics .date-filter {
      flex-wrap: wrap;
    }
    .analytics .date-filter > :global(.form-field) {
      min-width: 0;
      flex: 1;
    }
  }
  .filter-group {
    display: flex;
    gap: 3px;
    align-items: center;
    border: 0;
    margin: 0;
    padding: 0;
    min-width: 0;
  }
  .filter-group legend {
    @include selectionTokens.selection-label;

    margin-bottom: 3px;
  }

  .duration-filter > :global(.form-field) {
    width: 105px;
  }
  .analytics {
    padding: 0.35rem 0;
    margin-bottom: 0.6rem;
    border: 0;
    background: transparent;
    color: var(--rankings-filter-text);
  }

  .analytics-filters {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    align-items: end;
  }

  .analytics-filters label {
    @include selectionTokens.selection-label;

    display: flex;
    flex-direction: column;
    gap: 0.3rem;
  }

  .analytics-filters select {
    @include selectionTokens.selection-dropdown;
  }

  .rankings-list {
    animation: slideUp 0.3s ease-in-out;
  }

  @keyframes slideUp {
    from {
      opacity: 0;
      transform: translateY(10px);
    }
    to {
      opacity: 1;
      transform: translateY(0);
    }
  }
</style>
