<script lang="ts">
  import type { RankingReport } from '../../models/RankingReport';
  import type { TalentFilter, TalentTree } from '../../models/TalentTree';
  import { clearTalent, pickTalent, cycleTalent, talentCounts } from '../../talents/talentFilter';
  import { loadTalentTree } from '../../talents/talentTrees';
  import {
    buildDifference,
    buildFilter,
    sameFilter,
    talentBuilds
  } from '../../talents/talentBuilds';
  import TalentFilterTree from './TalentFilterTree.svelte';

  interface Props {
    edition: string;
    /** The ranked spec's slug ("marksmanship-hunter"): ranking spec ids aren't the trees' ids. */
    specSlug: string;
    classSlug: string;
    /** The listed players, for how many take each talent. */
    reports: RankingReport[];
    filter: TalentFilter;
    onchange: (_filter: TalentFilter) => void;
  }

  let { edition, specSlug, classSlug, reports, filter, onchange }: Props = $props();

  let open = $state(false);
  let tree = $state<TalentTree | null | undefined>(undefined);
  const count = $derived(Object.keys(filter).length);
  const stats = $derived(talentCounts(reports));
  const share = (entryId: number) =>
    stats.withTalents ? (stats.counts[entryId] ?? 0) / stats.withTalents : 0;
  /** The most popular builds (a build of one player only shows when nothing is more common). */
  const builds = $derived(talentBuilds(reports));
  const shownBuilds = $derived(
    builds.filter((build, index) => index === 0 || build.players > 1).slice(0, 5)
  );
  function differenceText(index: number): string {
    if (index === 0) return 'most popular';
    const { added, removed } = buildDifference(
      shownBuilds[index]!.talents,
      shownBuilds[0]!.talents
    );
    const name = (id: number) => names.get(id) ?? `#${id}`;
    const parts = [...added.map((id) => `+${name(id)}`), ...removed.map((id) => `−${name(id)}`)];
    return parts.length > 4
      ? `${parts.length} talents differ from build 1`
      : `vs build 1: ${parts.join(', ')}`;
  }
  const names = $derived(
    new Map(
      (tree?.nodes ?? []).flatMap((node) => node.entries.map((entry) => [entry.id, entry.name]))
    )
  );

  // the tree only loads once the menu opens
  $effect(() => {
    if (!open) return;
    let current = true;
    void loadTalentTree(edition, specSlug).then((loaded) => {
      if (current) tree = loaded;
    });
    return () => {
      current = false;
    };
  });
</script>

<div class={['talent-filter', 'class-accent', classSlug]}>
  <button
    type="button"
    class={['toggle', count > 0 && 'active']}
    aria-expanded={open}
    aria-controls="talent-filter-menu"
    onclick={() => (open = !open)}
  >
    Talents{count ? ` (${count})` : ''}
  </button>

  {#if open}
    <div id="talent-filter-menu" class="menu" role="group" aria-label="Talent filter">
      {#if shownBuilds.length > 1}
        <section class="builds" aria-label="Popular builds">
          <h5>Popular builds</h5>
          <ol>
            {#each shownBuilds as build, index (build.key)}
              {@const buildOnly = buildFilter(build, builds)}
              <li>
                <button
                  type="button"
                  aria-pressed={sameFilter(filter, buildOnly)}
                  onclick={() => onchange(sameFilter(filter, buildOnly) ? {} : buildOnly)}
                >
                  {`Build ${index + 1}`}
                </button>
                <span>
                  {`${build.players} players (${Math.round(build.share * 100)}%) · best #${build.bestRank} · ${differenceText(index)}`}
                </span>
              </li>
            {/each}
          </ol>
        </section>
      {/if}
      {#if tree === undefined}
        <p class="note">Loading talents…</p>
      {:else if tree === null}
        <p class="note">No talent tree for this spec</p>
      {:else}
        <TalentFilterTree
          {tree}
          {filter}
          {share}
          onpick={(entryId) => onchange(pickTalent(filter, entryId, tree ?? null))}
          onclear={(entryId) => onchange(clearTalent(filter, entryId))}
        />
      {/if}

      <div class="selection">
        {#each Object.entries(filter) as [entryId, mode] (entryId)}
          <span class={['chip', mode]}>
            <button
              type="button"
              title="Switch between with and without"
              onclick={() => onchange(cycleTalent(filter, Number(entryId)))}
            >
              {`${mode === 'with' ? 'With' : 'Without'} ${names.get(Number(entryId)) ?? entryId}`}
            </button>
            <button
              type="button"
              aria-label={`Remove ${names.get(Number(entryId)) ?? entryId}`}
              onclick={() => onchange(clearTalent(filter, Number(entryId)))}
            >
              ×
            </button>
          </span>
        {/each}
        {#if count}
          <button type="button" class="link" onclick={() => onchange({})}>Clear</button>
        {:else}
          <span class="note">
            <b>Click</b> once to <span class="with">include</span>, <b>twice</b> to
            <span class="without">exclude</span>, <b>right click</b> to clear
          </span>
        {/if}
      </div>
      {#if count && stats.withoutTalents}
        <p class="note">{`${stats.withoutTalents} players without talent data hidden`}</p>
      {/if}
    </div>
  {/if}
</div>

<style>
  .talent-filter {
    --talent-with: #5ad17a;
    --talent-without: #f0605a;

    position: relative;
  }

  .toggle {
    min-height: 32px;
    padding: 4px 12px;
    border: 1px solid var(--selection-border, rgb(127 127 127 / 0.4));
    border-radius: 999px;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }

  .builds h5 {
    margin: 0 0 4px;
  }

  .builds ol {
    display: grid;
    gap: 4px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .builds li {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
  }

  .builds button {
    padding: 2px 10px;
    border: 1px solid var(--selection-border, rgb(127 127 127 / 0.4));
    border-radius: 999px;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }

  .builds button[aria-pressed='true'] {
    border-color: var(--talent-with);
    font-weight: 700;
  }

  .toggle.active {
    border-color: var(--talent-with);
    font-weight: 700;
  }

  .menu {
    position: absolute;
    z-index: 20;
    top: calc(100% + 6px);
    left: 0;
    display: grid;
    gap: 0.5rem;
    min-width: 300px;
    max-width: min(96vw, 1100px);
    max-height: 80vh;
    overflow: auto;
    padding: 0.75rem;
    border: 1px solid hsl(0 0% 30%);
    border-radius: 6px;
    background: hsl(220 12% 10%);
    color: #e6e4ea;
    box-shadow: 0 8px 24px rgb(0 0 0 / 0.45);
  }

  .selection {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    align-items: center;
  }

  .chip {
    display: inline-flex;
    align-items: center;
    gap: 2px;
    padding: 2px;
    border: 1px solid;
    border-radius: 4px;
    background: hsl(0 0% 15%);
    font-size: 0.85rem;
  }

  .chip button {
    padding: 0 4px;
    border: 0;
    background: none;
    color: inherit;
    cursor: pointer;
  }

  .chip button:hover {
    background: hsl(0 0% 30%);
  }

  .with {
    color: var(--talent-with);
  }

  .without {
    color: var(--talent-without);
  }

  .link {
    padding: 0;
    border: 0;
    background: none;
    color: inherit;
    text-decoration: underline;
    cursor: pointer;
  }

  .note {
    margin: 0;
    font-size: 0.85rem;
    opacity: 0.7;
  }
</style>
