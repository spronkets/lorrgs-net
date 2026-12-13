/** One choice of a talent node: the spell it teaches. */
export interface TalentEntry {
  id: number;
  name: string;
  spell_id: number;
  icon: string;
  index: number;
  passive: boolean;
  /** "spend_square" for (mostly active) talents drawn square in game, "spend_circle" for round ones. */
  entry_type?: string;
}

export interface TalentNode {
  id: number;
  /** Position in tree coordinates (one grid step is 600). */
  x: number;
  y: number;
  type: 'single' | 'choice' | 'hero_selection' | 'tiered' | string;
  max_ranks: number;
  tree: 'class' | 'hero' | 'spec' | string;
  hero_tree: string | null;
  hero_tree_slug: string | null;
  /** Three-tab trees: the tab (spec) the node is in, and the points that tab needs first. */
  tab?: number;
  required_points?: number;
  entries: TalentEntry[];
}

/** A spec's talent tree, ported from lorrgs: class | hero | spec trees, or WoW Forever's three tabs. */
export interface TalentTree {
  spec_id: number;
  tree_id: number;
  nodes: TalentNode[];
  edges: [number, number][];
  /** Node ids in the order of the in-game import string (empty where there is none). */
  node_order: number[];
  /** Three-tab trees: the spec id of each tab, and their names. */
  tabs?: number[];
  tab_names?: string[];
  max_points?: number;
  class_name?: string;
  spec_name?: string;
}

/** A player's talents: node entry id to rank. */
export type Talents = Record<string, number>;

/** Talent filter: entry id to "with" (only players taking it) or "without" (only players not taking it). */
export type TalentFilter = Record<string, 'with' | 'without'>;
