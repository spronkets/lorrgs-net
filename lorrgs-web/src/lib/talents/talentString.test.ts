import { describe, expect, it } from 'vitest';
import { modernTree, tabTree } from '../testing/talentFixture';
import { hasTalentString, talentString, wowheadTalentCalcUrl } from './talentString';

const BASE64 = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';

/** Reads a string back into bits, least significant first. */
function reader(value: string) {
  const bits = [...value].flatMap((char) => {
    const code = BASE64.indexOf(char);
    return Array.from({ length: 6 }, (_, bit) => (code >> bit) & 1);
  });
  let position = 0;
  return (width: number) => {
    let out = 0;
    for (let bit = 0; bit < width; bit++) out |= bits[position++] << bit;
    return out;
  };
}

describe('talent import string', () => {
  it('is only known for trees with a node order', () => {
    expect(hasTalentString(modernTree)).toBe(true);
    expect(hasTalentString(tabTree)).toBe(false);
    expect(wowheadTalentCalcUrl('ABC')).toBe('https://www.wowhead.com/talent-calc/blizzard/ABC');
  });

  it('writes the header and each node in order', () => {
    const read = reader(talentString(modernTree, { 11: 1, 22: 1, 52: 1, 61: 1 }));
    expect(read(8)).toBe(2);
    expect(read(16)).toBe(254);
    for (let index = 0; index < 16; index++) expect(read(8)).toBe(0);
    // node 1: selected, purchased, fully ranked, not a choice
    expect([read(1), read(1), read(1), read(1)]).toEqual([1, 1, 0, 0]);
    // node 2: choice, second entry
    expect([read(1), read(1), read(1), read(1), read(2)]).toEqual([1, 1, 0, 1, 1]);
    // node 5: hero selection, second entry
    expect([read(1), read(1), read(1), read(1), read(2)]).toEqual([1, 1, 0, 1, 1]);
    // node 6: one of two ranks
    expect([read(1), read(1), read(1), read(6), read(1)]).toEqual([1, 1, 1, 1, 0]);
    // node 98 is not in this spec's tree
    expect(read(1)).toBe(0);
  });

  it('marks untaken nodes unselected', () => {
    const read = reader(talentString(modernTree, {}));
    read(8 + 16 + 128);
    expect([read(1), read(1), read(1), read(1), read(1)]).toEqual([0, 0, 0, 0, 0]);
  });
});
