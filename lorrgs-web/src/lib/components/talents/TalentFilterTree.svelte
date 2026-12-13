<script lang="ts">
  import type { TalentEntry, TalentFilter, TalentTree } from '../../models/TalentTree';
  import { spellIconUrl } from '../../timelineUtils';
  import { CORNER, isDrawn, layoutTree, treePanels, treeStyle } from '../../talents/treeLayout';

  interface Props {
    tree: TalentTree;
    filter: TalentFilter;
    /** Share (0–1) of the listed players taking a talent. */
    share: (_entryId: number) => number;
    onpick: (_entryId: number) => void;
    onclear: (_entryId: number) => void;
  }

  let { tree, filter, share, onpick, onclear }: Props = $props();

  /** One half of a choice pill, in radii: thinner than a whole talent. */
  const HALF_WIDTH = 1.5;

  type Side = 'left' | 'right';
  interface Dot {
    entry: TalentEntry;
    cx: number;
    cy: number;
    r: number;
    w: number;
    side?: Side;
    square: boolean;
    state: 'with' | 'without' | 'fixed' | 'varies';
    percent: number;
    path: string;
  }

  const style = $derived(treeStyle(tree));
  const nodes = $derived(tree.nodes.filter(isDrawn));
  const drawing = $derived(layoutTree(treePanels(tree, nodes), style.filter));
  let hovered = $state<Dot | null>(null);

  /** One half of a choice pill: round at the outer end, flat at its centre `x`. */
  function halfPath(x: number, y: number, r: number, side: Side) {
    const w = HALF_WIDTH * r;
    const [end, sweep] = side === 'left' ? [x - w + r, 0] : [x + w - r, 1];
    return `M${x} ${y - r} H${end} A${r} ${r} 0 0 ${sweep} ${end} ${y + r} H${x} Z`;
  }

  const dots = $derived.by(() => {
    const list: Dot[] = [];
    for (const node of nodes) {
      const position = drawing.positions.get(node.id);
      if (!position) continue;
      const shape = style.shape(node);
      const r = drawing.radius;
      node.entries.forEach((entry, index) => {
        const side: Side | undefined = shape === 'choice' ? (index ? 'right' : 'left') : undefined;
        const w = side ? HALF_WIDTH * r : 2 * r;
        const cx = side ? position[0] + (side === 'right' ? w / 2 : -w / 2) : position[0];
        const percent = Math.round(share(entry.id) * 100);
        const mode = filter[entry.id];
        // unselected talents everyone (or no one) takes leave nothing to filter by
        const state = mode ?? (percent === 0 || percent === 100 ? 'fixed' : 'varies');
        list.push({
          entry,
          cx,
          cy: position[1],
          r,
          w,
          side,
          square: shape === 'square',
          state,
          percent,
          path: side ? halfPath(position[0], position[1], r, side) : ''
        });
      });
    }
    return list;
  });

  const modeLabel = { with: 'only players with it', without: 'only players without it' };
  function label(dot: Dot) {
    const mode = filter[dot.entry.id];
    return `${dot.entry.name}: ${dot.percent}% of players${mode ? `, showing ${modeLabel[mode]}` : ''}`;
  }

  function pct(value: number, total: number) {
    return `${(value / total) * 100}%`;
  }
</script>

<div class="tree-wrap" style:width={`${drawing.width}px`}>
  <svg
    class="tree"
    width={drawing.width}
    height={drawing.height}
    viewBox={`0 0 ${drawing.width} ${drawing.height}`}
    aria-hidden="true"
  >
    <defs>
      <clipPath id="talent-clip" clipPathUnits="objectBoundingBox">
        <circle cx="0.5" cy="0.5" r="0.5" />
      </clipPath>
      <clipPath id="talent-clip-square" clipPathUnits="objectBoundingBox">
        <rect width="1" height="1" rx={CORNER} />
      </clipPath>
      {#each dots as dot (dot.entry.id)}
        {#if dot.side}<clipPath id={`talent-clip-${dot.entry.id}`}>
            <path d={dot.path} />
          </clipPath>{/if}
      {/each}
    </defs>
    {#if style.dividers}
      {#each drawing.dividers as x (x)}<line
          class="divider"
          x1={x}
          y1="0"
          x2={x}
          y2={drawing.height}
        />{/each}
    {/if}
    {#each tree.edges as [from, to], index (index)}
      {@const a = drawing.positions.get(from)}
      {@const b = drawing.positions.get(to)}
      {#if a && b}<line class="edge" x1={a[0]} y1={a[1]} x2={b[0]} y2={b[1]} />{/if}
    {/each}
    {#each dots as dot (dot.entry.id)}
      {@const icon = spellIconUrl(dot.entry.icon)}
      <g class={['node', dot.state]}>
        {#if dot.side}
          <path class="bg" d={dot.path} />
        {:else if dot.square}
          <rect
            class="bg"
            x={dot.cx - dot.r}
            y={dot.cy - dot.r}
            width={2 * dot.r}
            height={2 * dot.r}
            rx={2 * dot.r * CORNER}
          />
        {:else}
          <circle class="bg" cx={dot.cx} cy={dot.cy} r={dot.r} />
        {/if}
        {#if icon}
          <image
            class="icon"
            href={icon}
            x={dot.cx - dot.w / 2}
            y={dot.cy - dot.r}
            width={dot.w}
            height={2 * dot.r}
            preserveAspectRatio="xMidYMid slice"
            clip-path={dot.side
              ? `url(#talent-clip-${dot.entry.id})`
              : dot.square
                ? 'url(#talent-clip-square)'
                : 'url(#talent-clip)'}
          />
        {/if}
        {#if dot.side}
          <path class="ring" d={dot.path} />
        {:else if dot.square}
          <rect
            class="ring"
            x={dot.cx - dot.r}
            y={dot.cy - dot.r}
            width={2 * dot.r}
            height={2 * dot.r}
            rx={2 * dot.r * CORNER}
          />
        {:else}
          <circle class="ring" cx={dot.cx} cy={dot.cy} r={dot.r} />
        {/if}
      </g>
    {/each}
  </svg>

  {#each drawing.labels as item (`${item.x}-${item.y}`)}
    <span
      class="label"
      style:left={pct(item.x, drawing.width)}
      style:top={pct(item.y, drawing.height)}
      style:font-size={`${style.filter.labelSize}px`}
    >
      {item.label}
    </span>
  {/each}

  {#each dots as dot (dot.entry.id)}
    <button
      type="button"
      class={[
        'hit',
        dot.side && `hit-${dot.side}`,
        dot.square && 'hit-square',
        dot.state === 'fixed' && 'locked'
      ]}
      style:left={pct(dot.cx - dot.w / 2, drawing.width)}
      style:top={pct(dot.cy - dot.r, drawing.height)}
      style:width={pct(dot.w, drawing.width)}
      style:height={pct(2 * dot.r, drawing.height)}
      aria-label={label(dot)}
      aria-pressed={filter[dot.entry.id] ? 'true' : 'false'}
      aria-disabled={dot.state === 'fixed' ? 'true' : undefined}
      onclick={() => dot.state !== 'fixed' && onpick(dot.entry.id)}
      oncontextmenu={(event) => {
        event.preventDefault();
        onclear(dot.entry.id);
      }}
      onpointerenter={() => (hovered = dot)}
      onpointerleave={() => (hovered = null)}
      onfocus={() => (hovered = dot)}
      onblur={() => (hovered = null)}
    ></button>
  {/each}

  {#if hovered}
    <div
      class="share"
      role="tooltip"
      style:left={pct(hovered.cx, drawing.width)}
      style:top={pct(hovered.cy + hovered.r, drawing.height)}
    >
      <strong>{hovered.entry.name}</strong>
      <span><b>{`${hovered.percent}%`}</b> of players</span>
      {#if hovered.entry.passive}<span class="passive">Passive</span>{/if}
    </div>
  {/if}
</div>

<style>
  .tree-wrap {
    --talent-with: #5ad17a;
    --talent-without: #f0605a;

    position: relative;
    max-width: 100%;
  }

  .tree {
    display: block;
    max-width: 100%;
    height: auto;
  }

  .label {
    position: absolute;
    transform: translate(-50%, -100%);
    line-height: 1;
    white-space: nowrap;
    color: hsl(0 0% 90%);
    pointer-events: none;
  }

  .edge {
    stroke: hsl(0 0% 30%);
    stroke-width: 1;
  }

  .divider {
    stroke: hsl(0 0% 30%);
    stroke-width: 1px;
    vector-effect: non-scaling-stroke;
  }

  .node .bg {
    fill: hsl(220 12% 8%);
  }

  .node .ring {
    fill: none;
    stroke-width: 1;
  }

  .node.with .ring {
    stroke: var(--talent-with);
    stroke-width: 2;
  }

  .node.without .ring {
    stroke: var(--talent-without);
    stroke-width: 2;
  }

  .node.without .icon {
    filter: grayscale(1);
    opacity: 0.6;
  }

  /* Taken by everyone or no one: nothing to filter by. */
  .node.fixed .icon {
    filter: grayscale(1) brightness(0.75) blur(0.5px);
    opacity: 0.2;
  }

  .node.fixed .ring {
    stroke: hsl(0 0% 30%);
  }

  .node.varies .icon {
    filter: grayscale(1);
    opacity: 0.8;
  }

  .node.varies .ring {
    stroke: hsl(0 0% 75%);
  }

  .hit {
    position: absolute;
    padding: 0;
    border: 0;
    border-radius: 50%;
    background: none;
    cursor: pointer;
  }

  .hit:hover {
    background: rgb(255 255 255 / 0.12);
  }

  .hit:focus-visible {
    outline: 2px solid #ffd100;
    outline-offset: 1px;
  }

  .hit.locked {
    cursor: default;
  }

  .hit-left {
    border-radius: 50% 0 0 50%;
  }

  .hit-right {
    border-radius: 0 50% 50% 0;
  }

  .hit-square {
    border-radius: 20%;
  }

  .share {
    position: absolute;
    z-index: 2;
    display: grid;
    gap: 2px;
    transform: translate(-50%, 6px);
    padding: 4px 8px;
    border: 1px solid hsl(0 0% 30%);
    border-radius: 4px;
    background: hsl(0 0% 5%);
    color: #e6e4ea;
    font-size: 13px;
    white-space: nowrap;
    pointer-events: none;
  }

  .share b {
    color: var(--class-accent, #ffd100);
  }

  .passive {
    font-size: 11px;
    opacity: 0.65;
  }
</style>
