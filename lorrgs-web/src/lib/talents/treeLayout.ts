/*
  Drawing talent trees, after lorrgs's TalentTreeGraph (MIT): the class tree | the hero trees stacked | the spec tree,
  or WoW Forever's three tabs side by side, placed in pixels from the trees' own coordinates.
*/
import type { TalentNode, TalentTree, Talents } from '../models/TalentTree';

/** One grid step in tree coordinates. */
export const GRID = 600;
/** Corner radius of a square talent, as a share of its size. */
export const CORNER = 0.2;

export type NodeShape = 'circle' | 'square' | 'choice';
export type Point = [number, number];

/** Sizes of one drawing, in pixels. */
export interface TreeView {
  /** Diameter of a talent. */
  nodeSize: number;
  /** Gap between neighbouring talents (one grid step apart). */
  nodeSpacing: number;
  /** Space between the trees, half of it around the drawing. */
  treeMargin: number;
  labelSize: number;
  labelSpacing: number;
}

export interface TreeStyle {
  /** The tree on a player's talent card (the rankings' hover card). */
  card: TreeView;
  /** The full tree of the analyzer's character panel. */
  detail: TreeView;
  /** The clickable tree of the talent filter. */
  filter: TreeView;
  /** Lines between the tabs of a three-tab tree. */
  dividers: boolean;
  shape: (node: TalentNode) => NodeShape;
}

export interface Panel {
  label?: string;
  nodes: TalentNode[];
  /** Panels sharing a column are stacked; by default each has its own. */
  column?: number;
  /** The area the panel takes at least, in tree coordinates. */
  bounds?: { x: Point; y: Point };
}

const SQUARE_ENTRY_TYPES = ['spend_square', 'spend_capstone_square'];

/** The in-game look: choice nodes split, "square" entries square, the rest round. */
export function ingameShape(node: TalentNode): NodeShape {
  if (node.entries.length > 1) return 'choice';
  if (node.entries.some((entry) => SQUARE_ENTRY_TYPES.includes(entry.entry_type ?? '')))
    return 'square';
  return 'circle';
}

const MODERN: TreeStyle = {
  card: { nodeSize: 18, nodeSpacing: 7, treeMargin: 16, labelSize: 11, labelSpacing: 6 },
  detail: { nodeSize: 34, nodeSpacing: 14, treeMargin: 32, labelSize: 14, labelSpacing: 10 },
  filter: { nodeSize: 24, nodeSpacing: 14, treeMargin: 24, labelSize: 14, labelSpacing: 8 },
  dividers: false,
  shape: ingameShape
};

const CLASSIC: TreeStyle = {
  card: { nodeSize: 24, nodeSpacing: 8, treeMargin: 20, labelSize: 11, labelSpacing: 8 },
  detail: { nodeSize: 38, nodeSpacing: 16, treeMargin: 36, labelSize: 14, labelSpacing: 14 },
  filter: { nodeSize: 32, nodeSpacing: 10, treeMargin: 30, labelSize: 18, labelSpacing: 20 },
  dividers: true,
  shape: () => 'square'
};

export function isTabTree(tree: TalentTree): boolean {
  return !!tree.tabs?.length;
}

/** Three-tab trees are drawn as in classic talent frames: square icons with lines between the tabs. */
export function treeStyle(tree: TalentTree): TreeStyle {
  return isTabTree(tree) ? CLASSIC : MODERN;
}

/** Nodes a player can spend points in (no hidden nodes, no hero tree selection). */
export function isDrawn(node: TalentNode): boolean {
  return node.max_ranks > 0 && node.type !== 'hero_selection';
}

/** Ranks a player put in a node: those of its highest ranked entry. */
export function nodeRank(node: TalentNode, talents: Talents): number {
  return Math.max(0, ...node.entries.map((entry) => talents[entry.id] || 0));
}

/** Points spent in each tab of a three-tab tree, eg. [31, 20, 0]; empty for other trees. */
export function pointsPerTab(tree: TalentTree, talents: Talents): number[] {
  const points = (tree.tabs ?? []).map(() => 0);
  for (const node of tree.nodes) {
    if (node.tab === undefined || node.tab >= points.length) continue;
    points[node.tab] += nodeRank(node, talents);
  }
  return points;
}

/** The hero tree a player chose: the one holding one of their talents. */
export function heroTreeName(tree: TalentTree, talents: Talents): string | null {
  return (
    tree.nodes.find((node) => node.hero_tree && node.entries.some((entry) => talents[entry.id]))
      ?.hero_tree ?? null
  );
}

/** The sections of a tree, left to right. Every hero tree is drawn, in the same slots, so graphs line up. */
export function treePanels(tree: TalentTree, nodes: TalentNode[]): Panel[] {
  if (isTabTree(tree)) {
    // each tab at least as wide as a typical tab and as tall as the tallest
    const tabs = (tree.tabs ?? []).map((_, tab) => nodes.filter((node) => node.tab === tab));
    const xs = tabs.map((tabNodes) => tabNodes.map((node) => node.x));
    const spans = xs
      .filter((x) => x.length)
      .map((x) => Math.max(...x) - Math.min(...x))
      .sort((a, b) => a - b);
    const span = spans[Math.floor(spans.length / 2)] ?? 0;
    const ys = nodes.map((node) => node.y);
    const y: Point = [Math.min(...ys), Math.max(...ys)];
    return tabs.map((tabNodes, tab) => {
      const x0 = xs[tab].length ? Math.min(...xs[tab]) : 0;
      return {
        label: tree.tab_names?.[tab] ?? `Tab ${tab + 1}`,
        nodes: tabNodes,
        bounds: { x: [x0, x0 + span], y }
      };
    });
  }
  const heroTrees = [...new Set(nodes.map((node) => node.hero_tree).filter(Boolean))] as string[];
  return [
    { label: tree.class_name ?? 'Class', nodes: nodes.filter((node) => node.tree === 'class') },
    ...heroTrees.map((heroTree) => ({
      label: heroTree,
      column: 1,
      nodes: nodes.filter((node) => node.hero_tree === heroTree)
    })),
    { label: tree.spec_name ?? 'Spec', nodes: nodes.filter((node) => node.tree === 'spec') }
  ];
}

/** How far talents reach out from their centres, in talent sizes: a choice pill is 1.5 talents wide. */
function reach(nodes: TalentNode[]): number {
  return nodes.some((node) => node.entries.length > 1) ? 0.75 : 0.5;
}

function extent(values: number[], bounds?: Point): Point {
  if (!values.length) return bounds ?? [0, 0];
  return [
    Math.min(...values, bounds?.[0] ?? Infinity),
    Math.max(...values, bounds?.[1] ?? -Infinity)
  ];
}

export interface TreeLayout {
  positions: Map<number, Point>;
  labels: { x: number; y: number; label: string }[];
  dividers: number[];
  radius: number;
  width: number;
  height: number;
}

/** Places the panels side by side (stacked within a column), each labelled on top, in pixels. */
export function layoutTree(panels: Panel[], view: TreeView): TreeLayout {
  const { nodeSize, nodeSpacing, treeMargin, labelSize, labelSpacing } = view;
  const scale = (nodeSize + nodeSpacing) / GRID;
  const boxes = panels.map((panel) => {
    const x = extent(
      panel.nodes.map((node) => node.x),
      panel.bounds?.x
    );
    const y = extent(
      panel.nodes.map((node) => node.y),
      panel.bounds?.y
    );
    const margin = panel.nodes.length ? reach(panel.nodes) * nodeSize : 0;
    const header = panel.label ? labelSize + labelSpacing : 0;
    return {
      x,
      y,
      margin,
      header,
      w: (x[1] - x[0]) * scale + 2 * margin,
      h: (y[1] - y[0]) * scale + 2 * margin
    };
  });
  const columns = new Map<number, number[]>();
  panels.forEach((panel, index) => {
    const column = panel.column ?? -index - 1;
    columns.set(column, [...(columns.get(column) ?? []), index]);
  });

  const positions = new Map<number, Point>();
  const labels: TreeLayout['labels'] = [];
  const dividers: number[] = [];
  const half = treeMargin / 2;
  let x = half;
  let height = 0;
  [...columns.values()].forEach((members, column) => {
    if (column > 0) dividers.push(x - half);
    const columnWidth = Math.max(...members.map((index) => boxes[index].w));
    let y = half;
    members.forEach((index, row) => {
      const [panel, box] = [panels[index], boxes[index]];
      if (row > 0) y += treeMargin;
      if (panel.label)
        labels.push({ x: x + columnWidth / 2, y: y + labelSize, label: panel.label });
      y += box.header;
      const offsetX = x + (columnWidth - box.w) / 2 + box.margin;
      const offsetY = y + box.margin;
      for (const node of panel.nodes)
        positions.set(node.id, [
          offsetX + (node.x - box.x[0]) * scale,
          offsetY + (node.y - box.y[0]) * scale
        ]);
      y += box.h;
    });
    height = Math.max(height, y + half);
    x += columnWidth + treeMargin;
  });
  return { positions, labels, dividers, radius: nodeSize / 2, width: x - half, height };
}

export interface TalentLink {
  /** The prerequisite (the upper talent) and the talent it leads to. */
  from: number;
  to: number;
  /** Ends in pixels, on the talents' edges rather than their centres. */
  start: Point;
  end: Point;
}

/**
 * The links between drawn talents, each once and pointing down the tree (the data lists some both ways), with their
 * ends pulled in to the talents' edges by `radius` so arrow heads stay visible.
 */
export function talentLinks(
  tree: TalentTree,
  positions: Map<number, Point>,
  radius: number
): TalentLink[] {
  const seen = new Set<string>();
  const links: TalentLink[] = [];
  for (const [a, b] of tree.edges) {
    const [pa, pb] = [positions.get(a), positions.get(b)];
    if (!pa || !pb || a === b) continue;
    const key = a < b ? `${a}-${b}` : `${b}-${a}`;
    if (seen.has(key)) continue;
    seen.add(key);
    const downward = pa[1] < pb[1] || (pa[1] === pb[1] && pa[0] < pb[0]);
    const [from, to, p, q] = downward ? [a, b, pa, pb] : [b, a, pb, pa];
    const [dx, dy] = [q[0] - p[0], q[1] - p[1]];
    // leave each talent where the link crosses its square: a radius along the link's longer axis
    const t = Math.min(0.45, radius / Math.max(Math.abs(dx), Math.abs(dy)));
    links.push({
      from,
      to,
      start: [p[0] + dx * t, p[1] + dy * t],
      end: [q[0] - dx * t, q[1] - dy * t]
    });
  }
  return links;
}

/** A talent's state as drawn: every rank taken, some ranks taken, or none. */
export type RankState = 'maxed' | 'partial' | 'untaken';

export function rankState(node: TalentNode, talents: Talents): RankState {
  const rank = nodeRank(node, talents);
  return rank <= 0 ? 'untaken' : rank >= node.max_ranks ? 'maxed' : 'partial';
}

/** The entry a player chose in a choice node, or null if they took none. */
export function chosenEntry(node: TalentNode, talents: Talents) {
  return node.entries.find((entry) => (talents[entry.id] || 0) > 0) ?? null;
}
