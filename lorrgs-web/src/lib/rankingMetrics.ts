/** Ranking metrics a role can be ranked by, as in lorrgs: the first is the role's default. */
export type RankingMetric = 'dps' | 'hps' | 'bossdps';

export const METRIC_LABELS: Record<RankingMetric, string> = {
  dps: 'Damage',
  hps: 'Healing',
  bossdps: 'Boss damage'
};

const ROLE_METRICS: Record<string, RankingMetric[]> = {
  tank: ['dps', 'hps', 'bossdps'],
  heal: ['hps', 'dps', 'bossdps'],
  mdps: ['dps', 'bossdps'],
  rdps: ['dps', 'bossdps']
};

/** The metrics of a role by its code (tank, heal, mdps, rdps); unknown roles rank by damage only. */
export function metricsForRole(
  roleCode: string | null | undefined,
  fallback: RankingMetric = 'dps'
): RankingMetric[] {
  return ROLE_METRICS[String(roleCode ?? '').toLowerCase()] ?? [fallback];
}

/** The chosen metric when the role offers it, otherwise the role's default. */
export function resolveMetric(
  choice: string | null | undefined,
  metrics: RankingMetric[]
): RankingMetric {
  return metrics.find((metric) => metric === choice) ?? metrics[0];
}
