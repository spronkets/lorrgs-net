/*
  Talent filter of the spec rankings, as in lorrgs: only players with (or without) some talents.
  Kept in the URL as `?talents=<entry id>,-<entry id>` ("-" for "without").
*/
import type { TalentFilter, TalentTree, Talents } from '../models/TalentTree';
import type { RankingReport } from '../models/RankingReport';

export const TALENT_URL_PARAM = 'talents';

export function parseTalentFilter(value: string | null | undefined): TalentFilter {
  const filter: TalentFilter = {};
  for (const part of (value ?? '').split(',')) {
    const id = Number.parseInt(part, 10);
    if (!id) continue;
    filter[Math.abs(id)] = id > 0 ? 'with' : 'without';
  }
  return filter;
}

export function formatTalentFilter(filter: TalentFilter): string {
  return Object.entries(filter)
    .map(([id, mode]) => `${mode === 'with' ? '' : '-'}${id}`)
    .join(',');
}

/** Click: only with → only without → off. */
export function cycleTalent(filter: TalentFilter, entryId: number): TalentFilter {
  const next = { ...filter };
  const mode = next[entryId];
  if (!mode) next[entryId] = 'with';
  else if (mode === 'with') next[entryId] = 'without';
  else delete next[entryId];
  return next;
}

/** Like cycleTalent, but a choice node allows one of its entries: picking one drops the others. */
export function pickTalent(
  filter: TalentFilter,
  entryId: number,
  tree: TalentTree | null
): TalentFilter {
  const next = cycleTalent(filter, entryId);
  if (!filter[entryId]) {
    const node = tree?.nodes.find((item) => item.entries.some((entry) => entry.id === entryId));
    for (const entry of node?.entries ?? []) if (entry.id !== entryId) delete next[entry.id];
  }
  return next;
}

export function clearTalent(filter: TalentFilter, entryId: number): TalentFilter {
  const next = { ...filter };
  delete next[entryId];
  return next;
}

/** The ranked player's talents, when loaded and not empty. */
export function reportTalents(report: RankingReport): Talents | undefined {
  const talents = report.players?.[0]?.talents;
  return talents && Object.keys(talents).length ? talents : undefined;
}

/** Every "with" talent and none of the "without" ones; players without talents never match an active filter. */
export function matchesTalents(report: RankingReport, filter: TalentFilter | undefined): boolean {
  const selected = Object.entries(filter ?? {});
  if (!selected.length) return true;
  const talents = reportTalents(report);
  if (!talents) return false;
  return selected.every(([id, mode]) => talents[id] > 0 === (mode === 'with'));
}

/** How many of the listed players take each talent. */
export function talentCounts(reports: RankingReport[]) {
  const counts: Record<string, number> = {};
  let withTalents = 0;
  for (const report of reports) {
    const talents = reportTalents(report);
    if (!talents) continue;
    withTalents++;
    for (const [entryId, rank] of Object.entries(talents))
      if (rank > 0) counts[entryId] = (counts[entryId] ?? 0) + 1;
  }
  return { counts, withTalents, withoutTalents: reports.length - withTalents };
}
