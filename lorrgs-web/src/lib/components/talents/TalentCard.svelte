<script lang="ts">
  import type { TalentTree, Talents } from '../../models/TalentTree';
  import { loadTalentTree } from '../../talents/talentTrees';
  import { heroTreeName, pointsPerTab } from '../../talents/treeLayout';
  import TalentTreeGraph from './TalentTreeGraph.svelte';

  interface Props {
    edition: string;
    /** The ranked spec's slug ("marksmanship-hunter"): ranking spec ids aren't the trees' ids. */
    specSlug: string;
    classSlug: string;
    playerName: string;
    talents: Talents | null | undefined;
    /** The hovered name: the card sits below it, or above when there is no room, inside the window. */
    anchor: DOMRect;
  }

  let { edition, specSlug, classSlug, playerName, talents, anchor }: Props = $props();

  const MARGIN = 16;
  const OFFSET = 8;

  let tree = $state<TalentTree | null | undefined>(undefined);
  let card = $state<HTMLElement | null>(null);
  let position = $state<{ left: number; top: number } | null>(null);
  const hasTalents = $derived(!!talents && Object.keys(talents).length > 0);

  $effect(() => {
    let current = true;
    tree = undefined;
    if (hasTalents)
      void loadTalentTree(edition, specSlug).then((loaded) => {
        if (current) tree = loaded;
      });
    return () => {
      current = false;
    };
  });

  $effect(() => {
    if (!card) return;
    const element = card;
    const place = () => {
      const { width, height } = element.getBoundingClientRect();
      let top = anchor.bottom + OFFSET;
      if (top + height > window.innerHeight - MARGIN)
        top = Math.max(MARGIN, anchor.top - height - OFFSET);
      const left = Math.max(MARGIN, Math.min(anchor.left, window.innerWidth - width - MARGIN));
      position = { left, top };
    };
    place();
    const observer = typeof ResizeObserver === 'function' ? new ResizeObserver(place) : null;
    observer?.observe(element);
    return () => observer?.disconnect();
  });

  const heroTree = $derived(tree && talents ? heroTreeName(tree, talents) : null);
  const tabPoints = $derived(tree && talents ? pointsPerTab(tree, talents) : []);
</script>

<div
  bind:this={card}
  class={['talent-card', 'class-accent', classSlug]}
  role="tooltip"
  style:left={position ? `${position.left}px` : undefined}
  style:top={position ? `${position.top}px` : undefined}
  style:visibility={position ? undefined : 'hidden'}
>
  <header>
    <span class="name">{playerName}</span>
    {#if heroTree}<span class="hero">{heroTree}</span>{/if}
    {#if tabPoints.length}<span class="points">{tabPoints.join(' / ')}</span>{/if}
  </header>
  {#if !hasTalents}
    <p class="note">No talent data for this fight</p>
  {:else if tree === undefined}
    <p class="note">Loading talents…</p>
  {:else if tree === null}
    <p class="note">No talent tree for this spec</p>
  {:else if talents}
    <TalentTreeGraph {tree} {talents} />
  {/if}
</div>

<style>
  .talent-card {
    position: fixed;
    z-index: 1050;
    display: grid;
    gap: 0.5rem;
    width: fit-content;
    min-width: 200px;
    max-width: calc(100vw - 32px);
    padding: 0.5rem;
    border: 1px solid var(--talent-panel-line);
    border-radius: 6px;
    background: var(--talent-panel);
    color: var(--talent-heading);
    pointer-events: none;
  }

  header {
    display: flex;
    align-items: baseline;
    gap: 0.5rem;
    width: 0;
    min-width: 100%;
  }

  .name {
    overflow: hidden;
    color: var(--class-accent, inherit);
    font-weight: 700;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .hero,
  .points {
    font-size: 0.85em;
    opacity: 0.8;
    white-space: nowrap;
  }

  .points {
    font-variant-numeric: tabular-nums;
  }

  .note {
    margin: 0;
    font-size: small;
    opacity: 0.65;
  }
</style>
