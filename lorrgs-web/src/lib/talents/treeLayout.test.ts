import { describe, expect, it } from 'vitest';
import { modernTree, tabTree } from '../testing/talentFixture';
import {
  heroTreeName,
  ingameShape,
  isDrawn,
  isTabTree,
  layoutTree,
  nodeRank,
  pointsPerTab,
  chosenEntry,
  rankState,
  talentLinks,
  treePanels,
  treeStyle
} from './treeLayout';

describe('talent tree layout', () => {
  it('draws spendable nodes in their in-game shapes', () => {
    expect(modernTree.nodes.filter(isDrawn).map((node) => node.id)).toEqual([1, 2, 3, 4, 6]);
    expect(modernTree.nodes.slice(0, 3).map(ingameShape)).toEqual(['square', 'choice', 'circle']);
    expect(treeStyle(modernTree).shape(modernTree.nodes[0])).toBe('square');
    expect(treeStyle(tabTree).shape(tabTree.nodes[0])).toBe('square');
    expect([isTabTree(modernTree), isTabTree(tabTree), treeStyle(tabTree).dividers]).toEqual([
      false,
      true,
      true
    ]);
  });

  it('ranks nodes, tab points and the chosen hero tree from the talents', () => {
    expect(nodeRank(modernTree.nodes[1], { 22: 1 })).toBe(1);
    expect(nodeRank(modernTree.nodes[1], {})).toBe(0);
    expect(pointsPerTab(tabTree, { 1011: 5, 1021: 1, 2011: 3, 3021: 1 })).toEqual([6, 3, 0]);
    expect(pointsPerTab(modernTree, { 11: 1 })).toEqual([]);
    expect(heroTreeName(modernTree, { 41: 1 })).toBe('Pack Leader');
    expect(heroTreeName(modernTree, { 11: 1 })).toBeNull();
  });

  it('puts class, the stacked hero trees and spec side by side', () => {
    const panels = treePanels(modernTree, modernTree.nodes.filter(isDrawn));
    expect(
      panels.map((panel) => [panel.label, panel.column, panel.nodes.map((node) => node.id)])
    ).toEqual([
      ['Hunter', undefined, [1, 2]],
      ['Sentinel', 1, [3]],
      ['Pack Leader', 1, [4]],
      ['Marksmanship', undefined, [6]]
    ]);
    const drawing = layoutTree(panels, treeStyle(modernTree).card);
    expect(drawing.labels.map((label) => label.label)).toEqual([
      'Hunter',
      'Sentinel',
      'Pack Leader',
      'Marksmanship'
    ]);
    // the hero trees share a column: same x, stacked
    const [sentinel, pack] = [drawing.positions.get(3)!, drawing.positions.get(4)!];
    expect(sentinel[0]).toBe(pack[0]);
    expect(pack[1]).toBeGreaterThan(sentinel[1]);
    expect(drawing.positions.get(6)![0]).toBeGreaterThan(sentinel[0]);
    expect(drawing.radius).toBe(9);
    expect(drawing.width).toBeGreaterThan(0);
  });

  it('gives each tab a panel at least a typical tab wide, with dividers between', () => {
    const unnamed = { ...tabTree, tab_names: undefined };
    const panels = treePanels(unnamed, tabTree.nodes);
    expect(panels.map((panel) => panel.label)).toEqual(['Tab 1', 'Tab 2', 'Tab 3']);
    expect(panels[2].bounds).toEqual({ x: [6000, 6000], y: [0, 600] }); // the median tab is one column wide
    const drawing = layoutTree(panels, treeStyle(tabTree).filter);
    expect(drawing.dividers).toHaveLength(2);
    expect(layoutTree([{ nodes: [] }], treeStyle(tabTree).card).labels).toEqual([]);
    expect(
      treePanels({ ...modernTree, class_name: undefined, spec_name: undefined }, []).map(
        (panel) => panel.label
      )
    ).toEqual(['Class', 'Spec']);
  });

  it("links each pair of talents once, pointing down the tree, ending at the talents' edges", () => {
    const positions = new Map<number, [number, number]>([
      [1, [0, 0]],
      [2, [0, 100]],
      [3, [100, 100]]
    ]);
    const tree = {
      ...tabTree,
      edges: [
        [2, 1],
        [1, 2],
        [2, 3],
        [1, 1],
        [1, 99]
      ] as [number, number][]
    };
    expect(talentLinks(tree, positions, 10)).toEqual([
      { from: 1, to: 2, start: [0, 10], end: [0, 90] },
      { from: 2, to: 3, start: [10, 100], end: [90, 100] }
    ]);
  });

  it('tells maxed, partial and untaken talents and the choice taken', () => {
    const [twoRanks, choice] = [modernTree.nodes[5], modernTree.nodes[1]];
    expect([2, 1, 0].map((rank) => rankState(twoRanks, { 61: rank }))).toEqual([
      'maxed',
      'partial',
      'untaken'
    ]);
    expect(chosenEntry(choice, { 22: 1 })?.name).toBe('Right Choice');
    expect(chosenEntry(choice, {})).toBeNull();
  });
});
