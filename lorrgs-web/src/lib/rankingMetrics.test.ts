import { describe, expect, it } from 'vitest';
import { metricsForRole, resolveMetric } from './rankingMetrics';

describe('ranking metrics', () => {
  it.each([
    ['tank', ['dps', 'hps', 'bossdps']],
    ['HEAL', ['hps', 'dps', 'bossdps']],
    ['mdps', ['dps', 'bossdps']],
    ['rdps', ['dps', 'bossdps']]
  ])('gives the %s role its lorrgs metrics, default first', (role, metrics) => {
    expect(metricsForRole(role)).toEqual(metrics);
  });

  it('ranks unknown roles by their fallback metric only', () => {
    expect(metricsForRole(undefined)).toEqual(['dps']);
    expect(metricsForRole('dps', 'hps')).toEqual(['hps']);
  });

  it('keeps a choice the role offers and otherwise uses its default', () => {
    expect(resolveMetric('bossdps', ['dps', 'bossdps'])).toBe('bossdps');
    expect(resolveMetric('hps', ['dps', 'bossdps'])).toBe('dps');
    expect(resolveMetric(null, ['hps', 'dps'])).toBe('hps');
  });
});
