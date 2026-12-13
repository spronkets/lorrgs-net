import { expect, it } from 'vitest';
import type { RankingReport } from '../models/RankingReport';
import { buildDifference, buildFilter, sameFilter, talentBuilds } from './talentBuilds';
import { matchesTalents } from './talentFilter';

const report = (talents?: Record<string, number>) =>
  ({ players: [{ talents }] }) as unknown as RankingReport;

const reports = [
  report({ 1: 1, 2: 1, 9: 0 }),
  report({ 1: 1, 3: 1 }),
  report({ 2: 1, 1: 1 }),
  report(),
  report({ 1: 1, 3: 1 }),
  report({ 1: 1, 3: 2 })
];

it('groups players by identical talents, most popular and best-ranked first', () => {
  const builds = talentBuilds(reports);
  expect(builds.map((build) => [build.key, build.players, build.bestRank])).toEqual([
    ['1:1,2:1', 2, 1],
    ['1:1,3:1', 2, 2],
    ['1:1,3:2', 1, 6]
  ]);
  expect(builds[0]!.share).toBe(0.4);
  expect(builds[0]!.talents).toEqual({ 1: 1, 2: 1 });
});

it('filters to exactly one build', () => {
  const builds = talentBuilds(reports);
  const filter = buildFilter(builds[0]!, builds);
  expect(filter).toEqual({ 2: 'with', 3: 'without' });
  expect(reports.filter((item) => matchesTalents(item, filter))).toHaveLength(2);
  expect(sameFilter(filter, { 3: 'without', 2: 'with' })).toBe(true);
  expect(sameFilter(filter, { 2: 'with' })).toBe(false);
  expect(sameFilter(filter, { 2: 'with', 3: 'with' })).toBe(false);
});

it('tells the talents two builds differ by', () => {
  expect(buildDifference({ 1: 1, 3: 1 }, { 1: 1, 2: 1, 4: 0 })).toEqual({
    added: [3],
    removed: [2]
  });
});
