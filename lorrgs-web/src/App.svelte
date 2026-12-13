<script lang="ts">
  import { Moon, Sun, Wrench } from '@lucide/svelte';
  import * as WorldDataApi from './lib/worldDataApi';
  import * as HttpApi from './lib/common/http/apiClient';

  import Alert from './lib/components/Alert.svelte';
  import Spinner from './lib/components/Spinner.svelte';
  import { onMount } from 'svelte';
  import * as API from './lib/api';
  import HomePage from './pages/HomePage.svelte';
  import LandingPage from './pages/LandingPage.svelte';
  import CompRankingsPage from './pages/CompRankingsPage.svelte';
  import ReportsPage from './pages/ReportsPage.svelte';
  import WorldDataPage from './pages/WorldDataPage.svelte';
  import RotationAnalyzerPage from './pages/RotationAnalyzerPage.svelte';
  import {
    findEdition,
    getApiEditionSlug,
    getEditionOptions,
    getRaidsForEdition
  } from './lib/raidCatalog';
  import type { WorldDataSnapshot } from './lib/models/WorldDataSnapshot';
  import type { RaidCatalog } from './lib/models/RaidCatalog';
  import { MANUAL_REPORT_QUERY_KEYS } from './lib/manualReports';
  import { assetUrl } from './lib/assetUrl';

  let currentPage = 'home';
  let worldData: Required<WorldDataSnapshot> = {
    classes: [],
    specs: [],
    roles: [],
    bosses: [],
    zones: [],
    spells: [],
    trinkets: [],
    seasons: []
  };
  let raidCatalog: RaidCatalog = {
    editions: [],
    instances: {}
  };
  let loading = true;
  let error = '';
  let theme = 'light';
  let hasHydratedQuery = false;
  let selectedVersion = '';
  let worldDataRequest = 0;
  let toolsMenu: HTMLDetailsElement;

  function openTool(page: string) {
    currentPage = page;
    toolsMenu.open = false;
  }

  const THEME_STORAGE_KEY = 'lorrgs-theme';
  const PAGE_QUERY_KEY = 'page';
  const APP_PAGES = new Set(['home', 'spec', 'comp', 'reports', 'worlddata', 'rotation']);

  function applyTheme(nextTheme: string) {
    theme = nextTheme === 'dark' ? 'dark' : 'light';
  }

  function toggleTheme() {
    applyTheme(theme === 'dark' ? 'light' : 'dark');
    localStorage.setItem(THEME_STORAGE_KEY, theme);
  }

  function initializeTheme() {
    const storedTheme = localStorage.getItem(THEME_STORAGE_KEY);
    if (storedTheme === 'light' || storedTheme === 'dark') {
      applyTheme(storedTheme);
      return;
    }

    const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
    applyTheme(prefersDark ? 'dark' : 'light');
  }

  function initializeSelectionsFromQuery() {
    const params = new URLSearchParams(window.location.search);
    const requestedPage = params.get(PAGE_QUERY_KEY);
    const queryEdition = params.get('edition') || '';
    // Validated against the raid catalog once it loads.
    if (queryEdition) selectedVersion = queryEdition;

    if (requestedPage && APP_PAGES.has(requestedPage)) {
      currentPage = requestedPage;
    } else if (params.get('spec') && !params.get('spec')?.includes('.')) {
      currentPage = 'spec';
    }
  }

  function openRankings(mode: 'spec' | 'comp') {
    const url = new URL(window.location.href);
    url.searchParams.set(PAGE_QUERY_KEY, mode);
    if (mode === 'spec') {
      const spec = url.searchParams.get('spec');
      url.searchParams.delete('spec');
      url.searchParams.delete('role');
      if (spec && !spec.includes('.')) url.searchParams.set('spec', spec);
    } else {
      url.searchParams.delete('compPage');
      const specs = url.searchParams.getAll('spec').filter((spec) => spec.includes('.'));
      url.searchParams.delete('spec');
      specs.forEach((spec) => url.searchParams.append('spec', spec));
    }
    window.history.replaceState({}, '', `${url.pathname}${url.search}${url.hash}`);
    currentPage = mode;
  }

  function syncPageQueryParam() {
    const url = new URL(window.location.href);

    if (currentPage === 'home') {
      url.searchParams.delete(PAGE_QUERY_KEY);
    } else {
      url.searchParams.set(PAGE_QUERY_KEY, currentPage);
    }

    const nextUrl = `${url.pathname}${url.search}${url.hash}`;
    window.history.replaceState({}, '', nextUrl);
  }

  async function loadWorldData() {
    const request = ++worldDataRequest;
    try {
      const apiHealthy = await HttpApi.waitForHealthReady();
      if (!apiHealthy) {
        throw new Error('API is not ready yet (health endpoint did not return healthy).');
      }

      const initialRaidCatalog = await API.getRaidCatalog();
      if (request !== worldDataRequest) return;
      selectedVersion = findEdition(initialRaidCatalog, selectedVersion)?.name ?? '';
      if (!selectedVersion) {
        const versions = getEditionOptions(initialRaidCatalog);
        selectedVersion =
          versions.find((version) => getRaidsForEdition(initialRaidCatalog, version).length > 0) ||
          versions[0] ||
          '';
      }
      const edition = getApiEditionSlug(initialRaidCatalog, selectedVersion);
      if (!edition) throw new Error('The raid catalog did not provide any editions.');

      const [classes, specs, roles, bosses, zones, spells, trinkets, seasons] = await Promise.all([
        WorldDataApi.getClasses(edition),
        WorldDataApi.getSpecs(edition),
        WorldDataApi.getRoles(edition),
        WorldDataApi.getBosses(edition),
        WorldDataApi.getZones(edition),
        WorldDataApi.getSpells(edition),
        WorldDataApi.getTrinkets(edition),
        WorldDataApi.getSeasons(edition)
      ]);

      if (request !== worldDataRequest) return;
      worldData = { classes, specs, roles, bosses, zones, spells, trinkets, seasons };
      raidCatalog = initialRaidCatalog;
      error = '';
    } catch (err: unknown) {
      if (request !== worldDataRequest) return;
      error = err instanceof Error ? err.message : 'Unknown error';
      console.error('Failed to load world data:', err);
    } finally {
      if (request === worldDataRequest) loading = false;
    }
  }

  onMount(() => {
    initializeTheme();
    initializeSelectionsFromQuery();
    hasHydratedQuery = true;
    loadWorldData();
  });

  $: if (typeof window !== 'undefined' && hasHydratedQuery) {
    void currentPage;
    syncPageQueryParam();
  }

  function changeEdition(version: string) {
    if (currentPage === 'reports' && version !== selectedVersion) {
      const url = new URL(window.location.href);
      for (const key of MANUAL_REPORT_QUERY_KEYS) url.searchParams.delete(key);
      url.searchParams.set('edition', version);
      window.history.replaceState({}, '', `${url.pathname}${url.search}${url.hash}`);
    }
    selectedVersion = version;
    loadWorldData();
  }
</script>

<svelte:window
  onkeydown={(event) => {
    if (event.key === 'Escape' && toolsMenu?.open) {
      toolsMenu.open = false;
      toolsMenu.querySelector('summary')?.focus();
    }
  }}
/>

<div class="app" class:theme-dark={theme === 'dark'} class:theme-light={theme === 'light'}>
  <header class="app-header">
    <nav class="app-nav" aria-label="Main navigation">
      <button
        class={['button', ['app-button', `brand-toggle`]]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        type="button"
        onclick={() => (currentPage = 'home')}
        aria-label="LorrgsNET home"
      >
        <img class="brand-logo" src={assetUrl('favicon.svg')} alt="" width="28" height="28" />
        LorrgsNET
      </button>
      <button
        class={['button', ['app-button', { active: currentPage === 'spec' }]]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        type="button"
        aria-current={currentPage === 'spec' ? 'page' : undefined}
        onclick={() => openRankings('spec')}
      >
        Spec Rankings
      </button>
      <button
        class={['button', ['app-button', { active: currentPage === 'comp' }]]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        type="button"
        aria-current={currentPage === 'comp' ? 'page' : undefined}
        onclick={() => openRankings('comp')}
      >
        Comp Rankings
      </button>
      <button
        class={['button', ['app-button', { active: currentPage === 'reports' }]]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        type="button"
        aria-current={currentPage === 'reports' ? 'page' : undefined}
        onclick={() => (currentPage = 'reports')}
      >
        Load Report
      </button>
      <details class="tools-menu" bind:this={toolsMenu}>
        <summary class:active={currentPage === 'worlddata' || currentPage === 'rotation'}>
          <Wrench size={16} aria-hidden="true" />Tools
        </summary>
        <div class="tools-options">
          <button
            class={['button', ['app-button', { active: currentPage === 'worlddata' }]]}
            data-tone="unstyled"
            data-outline="false"
            data-size="medium"
            type="button"
            onclick={() => openTool('worlddata')}
          >
            World Data
          </button>
          <button
            class={['button', ['app-button', { active: currentPage === 'rotation' }]]}
            data-tone="unstyled"
            data-outline="false"
            data-size="medium"
            type="button"
            onclick={() => openTool('rotation')}
          >
            Rotation Analyzer
          </button>
        </div>
      </details>
      <button
        class={['button', ['app-button', `theme-toggle`]]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        type="button"
        onclick={toggleTheme}
        aria-label={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
        title={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
      >
        {#if theme === 'dark'}
          <Sun size={18} strokeWidth={1.8} aria-hidden="true" />
        {:else}
          <Moon size={18} strokeWidth={1.8} aria-hidden="true" />
        {/if}
      </button>
    </nav>
  </header>

  <main class="app-main">
    {#if error}
      <Alert variant="error">{error}</Alert>
    {/if}

    {#if loading}
      <Spinner loadingText="Loading..." />
    {:else}
      {#if currentPage === 'home'}
        <LandingPage
          {worldData}
          {raidCatalog}
          {selectedVersion}
          onnavigate={openRankings}
          oneditionchange={changeEdition}
        />
      {:else if currentPage === 'spec'}
        <HomePage {worldData} {raidCatalog} {selectedVersion} oneditionchange={changeEdition} />
      {:else if currentPage === 'comp'}
        <CompRankingsPage
          {worldData}
          {raidCatalog}
          {selectedVersion}
          oneditionchange={changeEdition}
        />
      {:else if currentPage === 'worlddata'}
        <WorldDataPage {worldData} />
      {:else if currentPage === 'reports'}
        {#key selectedVersion}
          <ReportsPage
            {worldData}
            edition={getApiEditionSlug(raidCatalog, selectedVersion)}
            {raidCatalog}
            {selectedVersion}
            oneditionchange={changeEdition}
          />
        {/key}
      {:else if currentPage === 'rotation'}
        <RotationAnalyzerPage edition={getApiEditionSlug(raidCatalog, selectedVersion)} />
      {/if}
    {/if}
  </main>
  <footer class="app-footer">
    <p>
      LorrgsNET is a personal, unofficial adaptation of
      <a href="https://lorrgs.io/" target="_blank" rel="noreferrer">lorrgs.io</a>, with its Python
      API ported to .NET and its frontend rebuilt from scratch in Svelte. Combat data is retrieved
      from
      <a href="https://www.warcraftlogs.com/" target="_blank" rel="noreferrer">Warcraft Logs</a>,
      and item and ability tooltips are provided by
      <a href="https://www.wowhead.com/" target="_blank" rel="noreferrer">Wowhead</a>. World of
      Warcraft images and game artwork are copyright Blizzard Entertainment, Inc. World of Warcraft,
      Warcraft, and Blizzard Entertainment are trademarks or registered trademarks of Blizzard
      Entertainment, Inc. in the U.S. and/or other countries. LorrgsNET is not affiliated with or
      endorsed by lorrgs.io, Warcraft Logs, Wowhead, or Blizzard Entertainment.
    </p>
  </footer>
</div>

<style lang="scss">
  @use './lib/styles/classes';
  @use './lib/styles/factions';
  @use './lib/styles/colors';

  @include classes.class-styles;
  @include factions.faction-styles;

  :global(body) {
    margin: 0;
    padding: 0;
    color: #1c1332;
  }

  :global(html) {
    scroll-behavior: smooth;
  }

  :global(*) {
    box-sizing: border-box;
  }

  .app {
    @include colors.display-theme;
    @include classes.text-theme;

    --app-bg:
      radial-gradient(ellipse at 0% 0%, rgba(106, 62, 232, 0.07), transparent 45%),
      linear-gradient(180deg, #f6f6f8 0%, #efeef2 100%);
    --header-bg: rgba(255, 255, 255, 0.82);
    --header-line: rgba(63, 43, 110, 0.18);
    --title-color: #1b1034;
    --subtitle-color: #523e7f;
    --eyebrow-color: #82610f;
    --nav-bg: rgba(247, 245, 252, 0.78);
    --nav-line: #c1b6dc;
    --nav-text: #352260;
    --nav-hover-bg: #ffffff;
    --nav-hover-line: #826bb9;
    --main-text: #1c1332;
    --loading-color: #5d4b88;

    display: flex;
    flex-direction: column;
    min-height: 100vh;
    color: var(--main-text);
    background: var(--app-bg);
    background-attachment: fixed;
  }

  .app.theme-dark {
    @include colors.display-theme-dark;
    @include classes.text-theme-dark;

    --app-bg:
      radial-gradient(ellipse at 0% 0%, rgba(106, 62, 232, 0.12), transparent 45%),
      linear-gradient(180deg, #131218 0%, #17161c 100%);
    --header-bg: rgba(20, 12, 38, 0.82);
    --header-line: rgba(142, 120, 194, 0.24);
    --title-color: #ffffff;
    --subtitle-color: #c9c7d1;
    --eyebrow-color: #e1b755;
    --nav-bg: rgba(33, 22, 57, 0.88);
    --nav-line: #584584;
    --nav-text: #ffffff;
    --nav-hover-bg: #2f293c;
    --nav-hover-line: #8e76c5;
    --main-text: #ffffff;
    --loading-color: #c9c7d1;
  }

  .app-header {
    background: var(--header-bg);
    border-bottom: 1px solid var(--header-line);
    backdrop-filter: blur(8px);
    padding: 0.6rem 1.25rem;
    position: sticky;
    top: 0;
    z-index: 10;
  }

  :global(.brand-toggle.app-button) {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    margin: 0;
    padding: 0;
    border: none;
    background: transparent;
    font-size: 1.25rem;
    font-weight: 700;
    color: var(--title-color);
    font-family: inherit;
    cursor: pointer;
    transition:
      color 0.2s,
      transform 0.15s;
  }

  :global(.brand-toggle.app-button:hover) {
    color: #82610f;
  }

  :global(.brand-toggle.app-button:focus-visible) {
    outline: 2px solid #6a3ee8;
    outline-offset: 3px;
    border-radius: 0.35rem;
  }

  .app.theme-dark :global(.brand-toggle.app-button:hover) {
    color: #e9c97f;
  }

  .app.theme-dark :global(.brand-toggle.app-button:focus-visible) {
    outline-color: #e9c97f;
  }

  .app-nav {
    max-width: 1560px;
    margin: 0 auto;
    display: flex;
    flex-wrap: wrap;
    gap: 0.65rem;
    align-items: center;
  }

  .app-nav :global(.brand-toggle.app-button) {
    border: 0;
    background: transparent;
    padding: 0;
    margin-right: 0.6rem;
    color: var(--title-color);
    font-size: 1.15rem;
    box-shadow: none;
  }
  .tools-menu {
    position: relative;
    margin-left: auto;
  }
  .tools-menu summary {
    display: flex;
    align-items: center;
    gap: 0.35rem;
    list-style: none;
    cursor: pointer;
    color: var(--nav-text);
    padding: 0.4rem 0.6rem;
    font-size: 0.85rem;
  }
  .tools-menu summary::-webkit-details-marker {
    display: none;
  }
  .tools-options {
    position: absolute;
    right: 0;
    top: calc(100% + 8px);
    display: grid;
    gap: 6px;
    min-width: 180px;
    padding: 8px;
    background: var(--nav-bg);
    border: 1px solid var(--nav-line);
    border-radius: 6px;
    box-shadow: 0 6px 20px #0003;
  }
  .tools-options :global(button.app-button) {
    text-align: left;
  }
  .app-nav :global(.theme-toggle.app-button) {
    display: flex;
    padding: 6px;
    border-radius: 4px;
  }
  .app-footer {
    padding: 0.75rem 1.25rem;
    font-size: 0.75rem;
    color: var(--subtitle-color);
    line-height: 1.6;
  }
  .app-footer p {
    margin: 0;
  }
  .app-footer a {
    color: inherit;
  }

  .app-nav :global(button.app-button),
  .tools-menu summary {
    background: var(--nav-bg);
    border: 1px solid var(--nav-line);
    color: var(--nav-text);
    padding: 0.35rem 0.65rem;
    border-radius: 4px;
    cursor: pointer;
    font-size: 0.88rem;
    font-weight: 600;
    transition: all 0.2s;
  }

  .app-nav :global(button.app-button:hover),
  .tools-menu summary:hover {
    border-color: var(--nav-hover-line);
    background: var(--nav-hover-bg);
    transform: translateY(-1px);
  }

  .app-nav :global(button.active.app-button),
  .tools-menu summary.active,
  .tools-menu[open] summary {
    background: linear-gradient(135deg, #6a3ee8, #3d1fa8);
    border-color: #3d1fa8;
    color: #ffffff;
    box-shadow: 0 8px 18px rgba(61, 31, 168, 0.25);
  }

  .app-main {
    flex: 1;
    max-width: 1600px;
    margin: 0 auto;
    width: 100%;
    padding: 0.75rem 1.25rem 1.5rem;
  }

  @media (max-width: 900px) {
    .app-header {
      padding: 0.6rem 1rem;
    }

    @media (max-width: 600px) {
      .app-header {
        padding: 6px 10px;
      }
      .app-main {
        padding: 10px 10px 20px;
      }
      .app-nav {
        gap: 6px;
      }
      .app-nav :global(.brand-toggle.app-button) {
        flex: 1;
        margin: 0;
        text-align: left;
      }
      .app-nav > :global(button.app-button:not(.brand-toggle):not(.theme-toggle)) {
        order: 2;
        flex: 1 0 calc(50% - 6px);
        min-height: 40px;
      }
      .tools-menu {
        margin-left: 0;
      }
      .tools-menu summary,
      .app-nav :global(.theme-toggle.app-button) {
        min-height: 40px;
        padding: 10px;
      }
      .tools-options {
        background: var(--header-bg);
        backdrop-filter: blur(12px);
      }
    }

    .app-main {
      padding: 1.1rem 1rem 2rem;
    }
  }
</style>
