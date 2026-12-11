<script lang="ts">
  export let versions: string[] = [];
  export let selectedVersion = '';
  export let disabledVersions: string[] = [];
  export let getVersionIconUrl: (_version: string) => string;
  export let variant: 'cards' | 'select' = 'cards';
  export let placeholder = '— choose an edition —';

  export let onselect: ((_version: string) => void) | undefined = undefined;

  function onSelect(version: string) {
    if (!version || selectedVersion === version || disabledVersions.includes(version)) return;
    onselect?.(version);
  }
</script>

{#if variant === 'select'}
  <div class="edition-select-wrap" aria-label="Edition selection">
    <select
      class="edition-select"
      value={'' + selectedVersion}
      onchange={(event) => onSelect((event.currentTarget as HTMLSelectElement).value)}
    >
      <option value="">{placeholder}</option>
      {#each versions as version (version)}
        <option value={'' + version} disabled={disabledVersions.includes(version)}>
          {version}
        </option>
      {/each}
    </select>
  </div>
{:else}
  <div class="icon-strip" aria-label="Edition selection">
    {#each versions as version (version)}
      <button
        class={[
          'button',
          [
            'edition-selector-button',
            `icon-card`,
            {
              'version-card': true,
              active: selectedVersion === version,
              disabled: disabledVersions.includes(version)
            }
          ]
        ]}
        data-tone="unstyled"
        data-outline="false"
        data-size="medium"
        disabled={disabledVersions.includes(version)}
        onclick={() => onSelect(version)}
        title={version}
        type="button"
      >
        <span class="banner-frame">
          <span class="banner-image-stack">
            <img
              src={getVersionIconUrl(version)}
              alt=""
              aria-hidden="true"
              class="selector-icon banner-underlay"
            />
            <img
              src={getVersionIconUrl(version)}
              alt={version}
              class="selector-icon banner banner-base"
            />
          </span>
        </span>
      </button>
    {/each}
  </div>
{/if}

<style lang="scss">
  @use '../styles/selection-tokens' as selectionTokens;

  .edition-select-wrap,
  .icon-strip {
    @include selectionTokens.apply-selection-tokens;
  }

  .edition-select-wrap {
    width: 100%;
  }

  .edition-select {
    appearance: none;
    -webkit-appearance: none;
    width: 100%;
    min-width: 0;
    padding: var(--select-padding-y, 0.52rem) var(--select-padding-x, 0.62rem);
    padding-right: var(--select-padding-right, 2.1rem);
    background: var(--select-bg);
    background-image: var(--select-chevron-icon);
    background-repeat: no-repeat;
    background-position: right var(--select-chevron-offset, 0.72rem) center;
    background-size: var(--select-chevron-size, 0.72rem);
    border: 1px solid var(--select-border);
    color: var(--select-text);
    border-radius: var(--radius-md, 0.58rem);
    font-size: var(--control-font-size, 0.95rem);
    transition:
      border-color var(--transition-fast, 0.15s),
      box-shadow var(--transition-fast, 0.15s),
      background-color var(--transition-fast, 0.15s),
      color var(--transition-fast, 0.15s);
  }

  .edition-select:hover {
    border-color: var(--select-hover-border);
    background-color: var(--select-hover-bg);
    box-shadow: var(--select-hover-ring);
  }

  .edition-select:focus {
    outline: none;
    border-color: var(--select-focus-border);
    box-shadow: var(--select-focus-ring);
    background-color: var(--select-hover-bg);
  }

  option {
    background: #ffffff;
    color: var(--select-text);
    padding: 0.5rem;
  }

  option:checked {
    background: #d5e8f8;
    color: #15334f;
  }

  :global(.theme-dark) option {
    background: #13283d;
    color: #d5e8f8;
  }

  :global(.theme-dark) option:checked {
    background: #1f3f5f;
    color: #eef8ff;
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

  .selector-icon {
    display: block;
    width: 100%;
    height: 100%;
    aspect-ratio: 4 / 3;
    object-fit: contain;
  }

  .banner-image-stack {
    position: relative;
    display: block;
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
    position: relative;
    z-index: 1;
  }

  .selector-icon.banner-underlay {
    position: absolute;
    inset: 0;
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

  :global(.icon-card.version-card.edition-selector-button:disabled) {
    cursor: not-allowed;
    opacity: 0.55;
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
