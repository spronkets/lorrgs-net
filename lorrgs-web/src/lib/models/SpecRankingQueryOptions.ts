export type SpecRankingQueryOptions = {
  zoneId?: number;
  encounterId?: number;
  className?: string;
  specName?: string;
  difficultyId?: number;
  partition?: number;
  bracket?: number;
  serverRegion?: string;
  serverSlug?: string;
  filter?: string;
  hardModeLevel?: string;
  externalBuffs?: string;
  includeCombatantInfo?: boolean;
  includeOtherPlayers?: boolean;
  /** First ranked report to return (0-based). */
  offset?: number;
  /** Reports to return; only these get the per-report Warcraft Logs lookups. */
  limit?: number;
};
