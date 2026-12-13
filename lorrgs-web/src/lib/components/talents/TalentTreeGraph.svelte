<script lang="ts">
  import type { TalentEntry, TalentNode, TalentTree, Talents } from '../../models/TalentTree';
  import { wowheadSpellUrl } from '../../breakdownUtils';
  import { spellIconUrl } from '../../timelineUtils';
  import {
    chosenEntry,
    heroTreeName,
    isDrawn,
    isTabTree,
    layoutTree,
    nodeRank,
    pointsPerTab,
    rankState,
    talentLinks,
    treePanels,
    treeStyle,
    type TreeView
  } from '../../talents/treeLayout';

  interface Props {
    tree: TalentTree;
    talents: Talents;
    /** The hover card's tree, or the analyzer's full one. */
    size?: 'card' | 'detail';
    /** Wowhead's section for the talents' spell links; without it talents aren't links (the hover card). */
    edition?: string;
  }

  let { tree, talents, size = 'card', edition }: Props = $props();

  const id = $props.id();
  const style = $derived(treeStyle(tree));
  const tabbed = $derived(isTabTree(tree));
  const view: TreeView = $derived(style[size]);
  const nodes = $derived(tree.nodes.filter(isDrawn));
  const drawing = $derived(layoutTree(treePanels(tree, nodes), view));
  const links = $derived(talentLinks(tree, drawing.positions, drawing.radius));
  const tabPoints = $derived(pointsPerTab(tree, talents));
  const heroTree = $derived(heroTreeName(tree, talents));
  const byId = $derived(new Map(tree.nodes.map((node) => [node.id, node])));
  /** Room under each talent for its rank. */
  const badge = $derived(size === 'detail' ? 11 : 8);

  function taken(nodeId: number) {
    const node = byId.get(nodeId);
    return !!node && nodeRank(node, talents) > 0;
  }

  /** Talents of the hero tree the player didn't choose are dimmed, as the game hides them. */
  function otherHero(heroTreeName: string | null | undefined) {
    return !!heroTreeName && !!heroTree && heroTreeName !== heroTree;
  }

  function shape(node: TalentNode) {
    return style.shape(node);
  }

  /** What a talent shows: the choice taken, or both halves of an untaken choice. */
  function shown(node: TalentNode): TalentEntry[] {
    if (node.entries.length < 2) return node.entries.slice(0, 1);
    const chosen = chosenEntry(node, talents);
    return chosen ? [chosen] : node.entries.slice(0, 2);
  }

  function label(node: TalentNode) {
    const names = shown(node)
      .map((entry) => entry.name)
      .join(' / ');
    return `${names}: ${nodeRank(node, talents)}/${node.max_ranks}`;
  }

  function heading(text: string, index: number) {
    return tabbed ? `${text} (${tabPoints[index] ?? 0})` : text;
  }
</script>

<!-- A player's talents as the game and Wowhead's calculators draw them: icons, ranks, and lit links between taken talents. -->
<div
  class={['talent-tree', size, tabbed ? 'tabbed' : 'modern']}
  style:width={`${drawing.width}px`}
  style:height={`${drawing.height}px`}
  style:--talent-size={`${2 * drawing.radius}px`}
  style:--talent-badge={`${badge}px`}
  role="img"
  aria-label="Talent tree"
>
  <svg
    class="links"
    width={drawing.width}
    height={drawing.height}
    viewBox={`0 0 ${drawing.width} ${drawing.height}`}
    aria-hidden="true"
  >
    {#if tabbed}
      <defs>
        {#each ['taken', 'untaken'] as kind (kind)}
          <marker
            id={`${id}-arrow-${kind}`}
            class={['arrow', kind]}
            viewBox="0 0 6 6"
            refX="5"
            refY="3"
            markerWidth="3.5"
            markerHeight="3.5"
            orient="auto"
          >
            <path d="M0 0 L6 3 L0 6 Z" />
          </marker>
        {/each}
      </defs>
    {/if}
    {#if style.dividers}
      {#each drawing.dividers as x (x)}
        <line class="divider" x1={x} y1="0" x2={x} y2={drawing.height} />
      {/each}
    {/if}
    {#each links as link (`${link.from}-${link.to}`)}
      {@const lit = taken(link.from) && taken(link.to)}
      <line
        class={['link', lit && 'taken', otherHero(byId.get(link.to)?.hero_tree) && 'other-hero']}
        x1={link.start[0]}
        y1={link.start[1]}
        x2={link.end[0]}
        y2={link.end[1]}
        marker-end={tabbed ? `url(#${id}-arrow-${lit ? 'taken' : 'untaken'})` : undefined}
      />
    {/each}
  </svg>

  {#each drawing.labels as item, index (`${item.x}-${item.y}`)}
    <span
      class={['heading', otherHero(item.label) && 'other-hero']}
      style:left={`${item.x}px`}
      style:top={`${item.y}px`}
      style:font-size={`${view.labelSize}px`}
    >
      {heading(item.label, index)}
    </span>
  {/each}

  {#each nodes as node (node.id)}
    {@const position = drawing.positions.get(node.id)}
    {#if position}
      {@const entries = shown(node)}
      {@const rank = nodeRank(node, talents)}
      <svelte:element
        this={edition ? 'a' : 'span'}
        class={[
          'talent',
          shape(node),
          rankState(node, talents),
          otherHero(node.hero_tree) && 'other-hero'
        ]}
        style:left={`${position[0] - drawing.radius}px`}
        style:top={`${position[1] - drawing.radius}px`}
        href={edition ? wowheadSpellUrl(edition, entries[0].spell_id) : undefined}
        target={edition ? '_blank' : undefined}
        rel={edition ? 'noreferrer' : undefined}
        aria-label={label(node)}
        role={edition ? undefined : 'img'}
      >
        <span class="frame">
          <span class="icons">
            {#each entries as entry (entry.id)}
              {@const icon = spellIconUrl(entry.icon)}
              {#if icon}<img src={icon} alt="" loading="lazy" />{:else}<span class="blank"
                ></span>{/if}
            {/each}
          </span>
        </span>
        {#if size === 'detail' || rank > 0}
          <span class="rank">
            {tabbed || node.max_ranks > 1 ? `${rank}/${node.max_ranks}` : rank}
          </span>
        {/if}
      </svelte:element>
    {/if}
  {/each}
</div>

<style>
  .talent-tree {
    position: relative;
    max-width: none;
    color: var(--talent-heading);
  }

  .links {
    position: absolute;
    inset: 0;
    overflow: visible;
  }

  .link {
    stroke: var(--talent-link);
    stroke-width: 2;
    stroke-linecap: round;
  }

  .detail .link {
    stroke-width: 3;
  }

  .link.taken {
    stroke: var(--talent-link-taken);
  }

  .arrow path {
    fill: var(--talent-link);
  }

  .arrow.taken path {
    fill: var(--talent-link-taken);
  }

  .divider {
    stroke: var(--talent-panel-line);
    stroke-width: 1px;
  }

  .heading {
    position: absolute;
    transform: translate(-50%, -100%);
    line-height: 1;
    font-weight: 600;
    white-space: nowrap;
  }

  .other-hero {
    opacity: 0.35;
  }

  .talent {
    --ring: var(--talent-untaken);
    position: absolute;
    width: var(--talent-size);
    height: var(--talent-size);
    color: inherit;
    text-decoration: none;
  }

  .talent.partial {
    --ring: var(--talent-partial);
  }

  .talent.maxed {
    --ring: var(--talent-maxed);
  }

  /* The ring is the frame's background showing around the icons, so octagons get one too. */
  .frame {
    display: block;
    width: 100%;
    height: 100%;
    padding: 2px;
    background: var(--ring);
  }

  .card .frame {
    padding: 1px;
  }

  .icons {
    display: flex;
    width: 100%;
    height: 100%;
    overflow: hidden;
    gap: 1px;
    background: var(--talent-icon-bg);
  }

  .square .frame {
    border-radius: 18%;
  }

  .square .icons {
    border-radius: 14%;
  }

  .tabbed .square .frame,
  .tabbed .square .icons {
    border-radius: 3px;
  }

  .circle .frame,
  .circle .icons {
    border-radius: 50%;
  }

  .choice .frame,
  .choice .icons {
    clip-path: polygon(30% 0, 70% 0, 100% 30%, 100% 70%, 70% 100%, 30% 100%, 0 70%, 0 30%);
  }

  .icons img,
  .blank {
    flex: 1 1 0;
    min-width: 0;
    height: 100%;
    object-fit: cover;
  }

  .untaken .icons img {
    filter: var(--talent-untaken-filter);
  }

  .rank {
    position: absolute;
    right: -4px;
    bottom: -4px;
    min-width: calc(var(--talent-badge) + 4px);
    padding: 0 2px;
    border-radius: 3px;
    background: var(--talent-badge-bg);
    color: var(--talent-muted);
    font-size: var(--talent-badge);
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    line-height: 1.25;
    text-align: center;
  }

  .modern .rank {
    right: 50%;
    bottom: -6px;
    transform: translateX(50%);
  }

  .partial .rank {
    color: var(--talent-partial);
  }

  .maxed .rank {
    color: var(--talent-maxed);
  }

  a.talent:hover .frame,
  a.talent:focus-visible .frame {
    outline: 2px solid var(--talent-heading);
    outline-offset: 1px;
  }

  a.talent:focus-visible {
    outline: none;
  }
</style>
