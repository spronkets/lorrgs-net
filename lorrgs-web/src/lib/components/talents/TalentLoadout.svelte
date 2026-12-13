<script lang="ts">
  import type { TalentTree, Talents } from '../../models/TalentTree';
  import { loadTalentTree } from '../../talents/talentTrees';
  import { hasTalentString, talentString, wowheadTalentCalcUrl } from '../../talents/talentString';
  import { heroTreeName, pointsPerTab } from '../../talents/treeLayout';
  import TalentTreeGraph from './TalentTreeGraph.svelte';

  interface Props {
    edition: string;
    specId: number;
    talents: Talents;
  }

  let { edition, specId, talents }: Props = $props();

  let tree = $state<TalentTree | null | undefined>(undefined);
  let copied = $state<'copied' | 'failed' | null>(null);

  $effect(() => {
    let current = true;
    tree = undefined;
    void loadTalentTree(edition, specId).then((loaded) => {
      if (current) tree = loaded;
    });
    return () => {
      current = false;
    };
  });

  const importString = $derived(tree && hasTalentString(tree) ? talentString(tree, talents) : null);
  const heroTree = $derived(tree ? heroTreeName(tree, talents) : null);
  const tabPoints = $derived(tree ? pointsPerTab(tree, talents) : []);

  async function copy() {
    if (!importString) return;
    try {
      await navigator.clipboard.writeText(importString);
      copied = 'copied';
    } catch {
      copied = 'failed';
    }
  }
</script>

<!-- The player's talent tree and, for Retail, the in-game import string. -->
<section class="loadout" aria-label="Talent tree">
  <h4>
    Talent tree{#if heroTree}{` · ${heroTree}`}{/if}{#if tabPoints.length}{` · ${tabPoints.join(' / ')}`}{/if}
  </h4>
  {#if tree === undefined}
    <p class="note">Loading talents…</p>
  {:else if tree === null}
    <p class="note">No talent tree for this spec</p>
  {:else}
    <div class="graph"><TalentTreeGraph {tree} {talents} {edition} size="detail" /></div>
    {#if importString}
      <div class="import">
        <input aria-label="Talent import string" readonly value={importString} />
        <button type="button" onclick={copy}>Copy</button>
        <a href={wowheadTalentCalcUrl(importString)} target="_blank" rel="noreferrer">Wowhead</a>
        {#if copied}<span role="status">{copied === 'copied' ? 'Copied' : 'Copy failed'}</span>{/if}
      </div>
    {/if}
  {/if}
</section>

<style>
  .loadout {
    grid-column: 1 / -1;
  }

  h4 {
    margin: 0 0 8px;
  }

  .graph {
    overflow-x: auto;
    padding: 12px;
    border: 1px solid var(--talent-panel-line);
    border-radius: 8px;
    background: var(--talent-panel);
  }

  .graph > :global(*) {
    margin: 0 auto;
  }

  .import {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    align-items: center;
    margin-top: 8px;
  }

  .import input {
    flex: 1 1 280px;
    min-width: 0;
    font-family: monospace;
    font-size: 0.8rem;
  }

  .note {
    margin: 0;
    opacity: 0.7;
  }
</style>
