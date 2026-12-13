/*
  Builds of the spec rankings: ranked players grouped by identical talent loadouts, most popular first.
*/
import type { RankingReport } from '../models/RankingReport';
import type { TalentFilter, Talents } from '../models/TalentTree';
import { reportTalents } from './talentFilter';

export interface TalentBuild {
  key: string;
  talents: Talents;
  players: number;
  /** Share of the players with talent data. */
  share: number;
  /** The best (lowest) position in the list. */
  bestRank: number;
}

const taken = (talents: Talents) =>
  Object.entries(talents)
    .filter(([, rank]) => rank > 0)
    .sort(([a], [b]) => Number(a) - Number(b));

/** Players grouped by their talents, most popular first (ties: the best-ranked first). */
export function talentBuilds(reports: RankingReport[]): TalentBuild[] {
  const builds: Record<string, TalentBuild> = {};
  let withTalents = 0;
  reports.forEach((report, index) => {
    const talents = reportTalents(report);
    if (!talents) return;
    withTalents++;
    const entries = taken(talents);
    const key = entries.map(([id, rank]) => `${id}:${rank}`).join(',');
    const build = (builds[key] ??= {
      key,
      talents: Object.fromEntries(entries),
      players: 0,
      share: 0,
      bestRank: index + 1
    });
    build.players++;
  });
  return Object.values(builds)
    .map((build) => ({ ...build, share: build.players / withTalents }))
    .sort((a, b) => b.players - a.players || a.bestRank - b.bestRank);
}

/** Talent entry ids one build takes that another doesn't, and the reverse. */
export function buildDifference(build: Talents, base: Talents) {
  const has = (talents: Talents, id: string) => (talents[id] ?? 0) > 0;
  return {
    added: Object.keys(build)
      .filter((id) => has(build, id) && !has(base, id))
      .map(Number),
    removed: Object.keys(base)
      .filter((id) => has(base, id) && !has(build, id))
      .map(Number)
  };
}

/**
 * A filter that matches exactly the build among the listed builds: its talents that not every build takes,
 * and without the talents other builds take that it doesn't.
 */
export function buildFilter(build: TalentBuild, builds: TalentBuild[]): TalentFilter {
  const filter: TalentFilter = {};
  const everyone = (id: string) => builds.every((other) => (other.talents[id] ?? 0) > 0);
  for (const other of builds) {
    for (const id of Object.keys(other.talents)) {
      if ((build.talents[id] ?? 0) > 0) {
        if (!everyone(id)) filter[Number(id)] = 'with';
      } else {
        filter[Number(id)] = 'without';
      }
    }
  }
  return filter;
}

export function sameFilter(a: TalentFilter, b: TalentFilter): boolean {
  const keys = Object.keys(a);
  return (
    keys.length === Object.keys(b).length && keys.every((key) => a[Number(key)] === b[Number(key)])
  );
}
