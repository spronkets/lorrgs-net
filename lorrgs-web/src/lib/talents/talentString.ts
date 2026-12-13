/*
  In-game talent loadout import strings (Retail), after lorrgs (MIT), in the format of Blizzard's
  ClassTalentImportExport: bits packed least significant first, 6 per base64 character.
  Header: version (8), spec id (16), tree hash (128, zeros are accepted).
  Per node of the class tree, in id order: selected (1), then if selected: purchased (1),
  partially ranked (1) + ranks (6), choice node (1) + entry index (2).
*/
import type { TalentTree, Talents } from '../models/TalentTree';

const SERIALIZATION_VERSION = 2;
const BASE64 = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';

class BitWriter {
  private readonly bits: number[] = [];

  write(value: number, width: number) {
    for (let index = 0; index < width; index++) this.bits.push((value >> index) & 1);
  }

  toBase64(): string {
    let out = '';
    for (let index = 0; index < this.bits.length; index += 6) {
      let char = 0;
      for (let bit = 0; bit < 6; bit++) char |= (this.bits[index + bit] ?? 0) << bit;
      out += BASE64[char];
    }
    return out;
  }
}

/** Whether the tree has an import string (WoW Forever's three-tab trees do not). */
export function hasTalentString(tree: TalentTree): boolean {
  return tree.node_order.length > 0;
}

export function talentString(tree: TalentTree, talents: Talents): string {
  const writer = new BitWriter();
  writer.write(SERIALIZATION_VERSION, 8);
  writer.write(tree.spec_id, 16);
  for (let index = 0; index < 16; index++) writer.write(0, 8);
  const nodes = new Map(tree.nodes.map((node) => [node.id, node]));
  for (const nodeId of tree.node_order) {
    const node = nodes.get(nodeId);
    const entryIndex = node ? node.entries.findIndex((entry) => (talents[entry.id] ?? 0) > 0) : -1;
    if (!node || entryIndex < 0) {
      writer.write(0, 1);
      continue;
    }
    const isChoice = node.type === 'choice' || node.type === 'hero_selection';
    // a tiered node may list one entry per rank taken, or only the highest
    let rank = talents[node.entries[entryIndex].id];
    if (!isChoice) {
      const total = node.entries.reduce((sum, entry) => sum + (talents[entry.id] ?? 0), 0);
      const last = node.entries.findLastIndex((entry) => (talents[entry.id] ?? 0) > 0);
      rank = Math.min(node.max_ranks, Math.max(total, last + 1));
    }
    writer.write(1, 1);
    writer.write(1, 1);
    const partial = rank < node.max_ranks;
    writer.write(partial ? 1 : 0, 1);
    if (partial) writer.write(rank, 6);
    writer.write(isChoice ? 1 : 0, 1);
    if (isChoice) writer.write(entryIndex, 2);
  }
  return writer.toBase64();
}

export function wowheadTalentCalcUrl(value: string): string {
  return `https://www.wowhead.com/talent-calc/blizzard/${value}`;
}
