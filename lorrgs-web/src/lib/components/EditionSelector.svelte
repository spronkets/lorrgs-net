<script lang="ts">
  import { getEditionIconUrl, getEditionOptions } from '../raidCatalog';
  import type { RaidCatalog } from '../models/RaidCatalog';

  /**
   * The edition picker used on every page: heading and one card per catalog edition, in catalog
   * order, with the edition's icon. Pages only pass the catalog, the selection and a callback.
   */
  export let raidCatalog: RaidCatalog | null | undefined = undefined;
  export let selectedVersion = '';
  export let onselect: ((_version: string) => void) | undefined = undefined;

  $: versions = getEditionOptions(raidCatalog);

  function onSelect(version: string) {
    if (!version || selectedVersion === version) return;
    onselect?.(version);
  }
</script>

<section class="edition-selection" aria-label="Edition selection">
  <h3 class="edition-label">Edition</h3>
  <div class="icon-strip">
    {#each versions as version (version)}
      <button
        class={[
          'button',
          [
            'edition-selector-button',
            'icon-card',
            { 'version-card': true, active: selectedVersion === version }
          ]
        ]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        aria-pressed={selectedVersion === version}
        onclick={() => onSelect(version)}
        title={version}
        type="button"
      >
        <span class="banner-frame">
          <span class="banner-image-stack">
            <span class="logo-box">
              <img
                src={getEditionIconUrl(raidCatalog, version)}
                alt=""
                aria-hidden="true"
                class="selector-icon banner-underlay"
              />
              <img
                src={getEditionIconUrl(raidCatalog, version)}
                alt={version}
                class="selector-icon banner banner-base"
              />
            </span>
          </span>
        </span>
      </button>
    {/each}
  </div>
</section>

<style lang="scss">
  @use '../styles/selection-tokens' as selectionTokens;

  .edition-selection {
    @include selectionTokens.apply-selection-tokens;

    display: grid;
    gap: var(--space-3, 0.62rem);
  }

  .edition-label {
    @include selectionTokens.selection-label;

    margin: 0;
  }

  .icon-strip {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
    gap: var(--space-4, 0.75rem);
  }

  :global(.icon-card.edition-selector-button) {
    display: flex;
    flex-direction: column;
    align-items: stretch;
    gap: var(--space-1, 0.32rem);
    background: transparent;
    border: none;
    border-radius: 0;
    padding: 0;
    cursor: pointer;
    transition: none;
  }

  :global(.icon-card.version-card.edition-selector-button) {
    align-items: stretch;
    padding: 0;
    border: none;
    background: transparent;
    box-shadow: none;
    border-radius: 0;
    transition: none;
  }

  /*
   * Logo layout: a 4:3 card with the same inset on every side (percentage padding is relative to the
   * width), and each logo fitted and centred inside it. The logo files are trimmed to their artwork,
   * so fitting the file centres the artwork itself.
   */
  .banner-image-stack {
    display: block;
    box-sizing: border-box;
    aspect-ratio: 4 / 3;
    padding: 10%;
  }

  .logo-box {
    position: relative;
    display: block;
    width: 100%;
    height: 100%;
  }

  .selector-icon {
    position: absolute;
    inset: 0;
    display: block;
    width: 100%;
    height: 100%;
    object-fit: contain;
  }

  .banner-frame {
    border: 1px solid var(--select-border);
    border-radius: var(--radius-md, 0.58rem);
    padding: var(--space-1, 0.32rem);
    background: var(--select-bg);
    transition:
      border-color var(--transition-fast, 0.15s),
      box-shadow var(--transition-fast, 0.15s),
      background-color var(--transition-fast, 0.15s);
  }

  .selector-icon.banner {
    filter: var(--edition-logo-filter, none);
    transition: none;
  }

  .selector-icon.banner-base {
    z-index: 1;
  }

  .selector-icon.banner-underlay {
    pointer-events: none;
    filter: brightness(0) invert(0.35) blur(0.6px);
    transform: scale(1.025);
  }

  :global(.theme-dark) .selector-icon.banner-underlay {
    display: none;
  }

  :global(.icon-card.version-card.edition-selector-button:not(.active):hover) .banner-frame {
    border-color: var(--select-hover-border);
    box-shadow: var(--select-hover-ring);
    background: var(--select-hover-bg);
  }

  :global(.icon-card.version-card.edition-selector-button:not(.active):hover)
    .selector-icon.banner-base {
    filter: var(--edition-logo-hover-filter, none);
  }

  :global(.icon-card.version-card.edition-selector-button:hover) {
    transform: none;
  }

  :global(.icon-card.version-card.active.edition-selector-button) .banner-frame {
    border-color: var(--edition-card-active-border, var(--select-focus-border));
    box-shadow: var(--edition-card-active-ring, var(--select-focus-ring));
    background: var(--edition-card-bg, var(--select-bg));
  }

  :global(.icon-card.version-card.active.edition-selector-button) .selector-icon.banner-base {
    filter: var(--edition-logo-hover-filter, none);
  }

  :global(.icon-card.version-card.edition-selector-button:focus) {
    outline: none;
  }

  :global(.icon-card.version-card.edition-selector-button:focus-visible) {
    outline: none;
  }

  :global(.icon-card.version-card.edition-selector-button:focus-visible) .banner-frame {
    border-color: var(--edition-card-active-border, var(--select-focus-border));
    box-shadow: var(--edition-card-active-ring, var(--select-focus-ring));
    background: var(--edition-card-bg, var(--select-bg));
  }
</style>
