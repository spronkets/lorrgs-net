import { describe, expect, it } from 'vitest';
import type { RankingReport } from '../models/RankingReport';
import { modernTree } from '../testing/talentFixture';
import {
  clearTalent,
  cycleTalent,
  formatTalentFilter,
  matchesTalents,
  parseTalentFilter,
  pickTalent,
  talentCounts
} from './talentFilter';

const report = (talents?: Record<string, number> | null) =>
  ({ players: [{ talents }] }) as unknown as RankingReport;

describe('talent filter', () => {
  it('reads and writes the URL form, "-" for without', () => {
    expect(parseTalentFilter('11,-22,x,0,')).toEqual({ 11: 'with', 22: 'without' });
    expect(parseTalentFilter(null)).toEqual({});
    expect(formatTalentFilter({ 11: 'with', 22: 'without' })).toBe('11,-22');
  });

  it('cycles with, without, off and clears', () => {
    expect(cycleTalent({}, 5)).toEqual({ 5: 'with' });
    expect(cycleTalent({ 5: 'with' }, 5)).toEqual({ 5: 'without' });
    expect(cycleTalent({ 5: 'without' }, 5)).toEqual({});
    expect(clearTalent({ 5: 'with', 6: 'with' }, 5)).toEqual({ 6: 'with' });
  });

  it('keeps one entry of a choice node when picking', () => {
    expect(pickTalent({ 21: 'with', 11: 'with' }, 22, modernTree)).toEqual({
      22: 'with',
      11: 'with'
    });
    expect(pickTalent({ 21: 'with', 22: 'with' }, 22, modernTree)).toEqual({
      21: 'with',
      22: 'without'
    });
    expect(pickTalent({}, 999, null)).toEqual({ 999: 'with' });
  });

  it('matches players taking every "with" and no "without" talent', () => {
    const player = report({ 11: 1, 21: 1, 61: 0 });
    expect(matchesTalents(player, undefined)).toBe(true);
    expect(matchesTalents(player, { 11: 'with', 22: 'without', 61: 'without' })).toBe(true);
    expect(matchesTalents(player, { 22: 'with' })).toBe(false);
    expect(matchesTalents(report({}), { 11: 'with' })).toBe(false);
    expect(matchesTalents(report(null), { 11: 'without' })).toBe(false);
    expect(matchesTalents({} as RankingReport, { 11: 'without' })).toBe(false);
  });

  it('counts the players taking each talent', () => {
    expect(talentCounts([report({ 11: 1, 21: 0 }), report({ 11: 2 }), report(undefined)])).toEqual({
      counts: { 11: 2 },
      withTalents: 2,
      withoutTalents: 1
    });
  });
});
