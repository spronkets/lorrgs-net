import type { ReportTimeline } from './ReportTimeline';
import type { RankingCast } from './RankingCast';

export type RankingPlayer = {
  parsePercentile?: number | null;
  /** Rank among all parses of the spec on this boss; approximate when parseRankApproximate. */
  parseRank?: number | null;
  parseRankApproximate?: boolean;
  /** Number of parses parseRank is out of. */
  parseTotal?: number | null;
  timeline?: ReportTimeline | null;
  roleCode?: string;
  playerId: number;
  name: string;
  guildName?: string | null;
  factionId?: number | null;
  faction?: string | null;
  guildFaction?: number | null;
  serverRegion?: string | null;
  serverName?: string | null;
  serverSlug?: string | null;
  classId: number;
  specId: number;
  specSlug: string;
  performance: number;
  casts?: RankingCast[];
  /** Talents as node entry id to rank (Retail and WoW Forever); absent until loaded, empty when the log has none. */
  talents?: Record<string, number> | null;
};
