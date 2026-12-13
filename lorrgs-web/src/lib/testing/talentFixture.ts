import type { TalentNode, TalentTree } from '../models/TalentTree';

const entry = (id: number, name: string, entryType = 'spend_circle', passive = true) => ({
  id,
  name,
  spell_id: id * 10,
  icon: `icon_${id}.jpg`,
  index: 100,
  passive,
  entry_type: entryType
});

const node = (
  id: number,
  x: number,
  y: number,
  tree: string,
  entries: TalentNode['entries'],
  extra: Partial<TalentNode> = {}
): TalentNode => ({
  id,
  x,
  y,
  type: entries.length > 1 ? 'choice' : 'single',
  max_ranks: 1,
  tree,
  hero_tree: null,
  hero_tree_slug: null,
  entries,
  ...extra
});

/** A small Retail-style tree: class | two hero trees | spec, with a square, a choice and a two-rank talent. */
export const modernTree: TalentTree = {
  spec_id: 254,
  tree_id: 1,
  class_name: 'Hunter',
  spec_name: 'Marksmanship',
  nodes: [
    node(1, 0, 0, 'class', [entry(11, 'Active Shot', 'spend_square', false)]),
    node(2, 600, 600, 'class', [entry(21, 'Left Choice'), entry(22, 'Right Choice')]),
    node(3, 0, 0, 'hero', [entry(31, 'Sentinel Talent')], {
      hero_tree: 'Sentinel',
      hero_tree_slug: 'sentinel'
    }),
    node(4, 0, 0, 'hero', [entry(41, 'Pack Talent')], {
      hero_tree: 'Pack Leader',
      hero_tree_slug: 'pack'
    }),
    node(5, 0, 0, 'hero', [entry(51, 'Sentinel'), entry(52, 'Pack Leader')], {
      type: 'hero_selection'
    }),
    node(6, 1200, 0, 'spec', [entry(61, 'Two Ranks')], { max_ranks: 2 }),
    node(7, 0, 0, 'spec', [], { max_ranks: 0 })
  ],
  edges: [
    [1, 2],
    [2, 99]
  ],
  node_order: [1, 2, 5, 6, 98]
};

/** A WoW Forever three-tab tree. */
export const tabTree: TalentTree = {
  spec_id: 62,
  tree_id: 2,
  tabs: [62, 63, 64],
  tab_names: ['Arcane', 'Fire', 'Frost'],
  max_points: 51,
  nodes: [
    node(101, 0, 0, 'spec', [entry(1011, 'Arcane One')], { tab: 0, max_ranks: 5 }),
    node(102, 600, 600, 'spec', [entry(1021, 'Arcane Two')], { tab: 0 }),
    node(201, 3000, 0, 'spec', [entry(2011, 'Fire One')], { tab: 1, max_ranks: 3 }),
    node(301, 6000, 0, 'spec', [entry(3011, 'Frost One')], { tab: 2 }),
    node(302, 6000, 0, 'spec', [entry(3021, 'Stray')], { tab: 5 })
  ],
  edges: [[101, 102]],
  node_order: []
};
