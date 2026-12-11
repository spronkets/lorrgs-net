import type { RankingReport } from './RankingReport';

export type SpecRankingData = {
  bossIconUrl?: string | null;
  specSlug: string;
  bossSlug: string;
  difficulty: string;
  metric: string;
  page?: number;
  hasMorePages?: boolean;
  totalCount?: number;
  /** Index of the first returned report within the ranked page. */
  offset?: number;
  /** Offset of the next window, or null when every ranked report is loaded. */
  nextOffset?: number | null;
  reports: RankingReport[];
  updated: string;
  isDirty: boolean;
  percentile: number | null;
};
