import { describe, expect, it } from 'vitest';
import {
  appendRankingWindow,
  getParseTier,
  getPerformanceLabel,
  getPerformanceUnit,
  formatRankingDuration,
  getDisplayPercentile,
  getTopPercentLabel,
  getRankingFilterError,
  getRankingReportLink,
  getPlayerProfileLink,
  getRotationAnalyzerLink,
  parseKillTime,
  toKillTimeInput,
  selectRankingReports,
  summarizeRankingReports
} from './rankingUtils';
import type { RankingFilters } from './models/rankings/RankingFilters';
import type { SpecRankingData } from './models/SpecRankingData';

const filters: RankingFilters = {
  region: '',
  minDuration: '',
  maxDuration: '',
  fromDate: '',
  toDate: ''
};
const reports = [
  {
    duration: 240000,
    startTime: '2026-10-20T12:00:00',
    players: [{ performance: 100, serverRegion: 'NA' }]
  },
  {
    duration: 300000,
    startTime: '2026-10-21T23:59:59.999',
    players: [{ performance: 200, serverRegion: 'EU' }]
  },
  {
    duration: 360000,
    startTime: '2026-10-22T00:00:00',
    players: [{ performance: 0, serverRegion: 'us' }]
  }
];

describe('ranking utilities', () => {
  it('links character profiles on the edition host using region and realm metadata', () => {
    const player = { name: 'Yunan', serverRegion: 'EU', serverName: 'Thunderstrike' };
    expect(getPlayerProfileLink(player, 'anniversary')).toBe(
      'https://fresh.warcraftlogs.com/character/eu/thunderstrike/yunan'
    );
    expect(
      getPlayerProfileLink({ ...player, serverRegion: 'NA', serverName: 'Area 52' }, 'retail')
    ).toBe('https://www.warcraftlogs.com/character/us/area-52/yunan');
    expect(getPlayerProfileLink({ ...player, serverSlug: 'canonical-realm' }, 'era')).toContain(
      '/character/eu/canonical-realm/yunan'
    );
    expect(getPlayerProfileLink(undefined, 'anniversary')).toBeNull();
    expect(getPlayerProfileLink({ ...player, serverName: '' }, 'anniversary')).toBeNull();
    expect(getPlayerProfileLink({ ...player, serverRegion: null }, 'anniversary')).toBeNull();
  });
  it('formats legacy kill-time links as minute and second duration inputs', () => {
    expect(toKillTimeInput('120')).toBe('2:00');
    expect(toKillTimeInput('2:05')).toBe('2:05');
    expect(toKillTimeInput('3605')).toBe('60:05');
    expect(toKillTimeInput('0')).toBe('0:00');
    expect(toKillTimeInput('')).toBe('');
    expect(toKillTimeInput('invalid')).toBe('invalid');
  });
  it('converts percentile to a top percentage without showing a misleading zero', () => {
    expect(getTopPercentLabel(99)).toBe('Top 1%');
    expect(getTopPercentLabel(95)).toBe('Top 5%');
    expect(getTopPercentLabel(98.5)).toBe('Top 2%');
    expect(getTopPercentLabel(100)).toBe('Top 1%');
    expect(getTopPercentLabel(99.99)).toBe('Top 1%');
    expect(getTopPercentLabel(0)).toBe('Top 100%');
    for (const value of [null, undefined, NaN, -1, 101])
      expect(getTopPercentLabel(value)).toBe('N/A');
  });
  it('formats percentile values with a safe fallback', () => {
    expect(getDisplayPercentile(81.234)).toBe('81.2%');
    expect(getDisplayPercentile(null)).toBe('N/A');
    expect(getDisplayPercentile(undefined)).toBe('N/A');
  });

  it('parses kill times with strict minute/second validation', () => {
    expect(parseKillTime('4:00')).toBe(240000);
    expect(parseKillTime('240')).toBe(240000);
    expect(parseKillTime('0:00')).toBe(0);
    expect(parseKillTime('')).toBeNull();
    for (const invalid of ['4:60', '-1', '4:1', '1.5', 'Infinity']) {
      expect(parseKillTime(invalid)).toBeNaN();
    }
    expect(getRankingFilterError({ ...filters, minDuration: '5:00', maxDuration: '4:00' })).toMatch(
      /Minimum/
    );
    expect(
      getRankingFilterError({ ...filters, fromDate: '2026-10-22', toDate: '2026-10-21' })
    ).toMatch(/From date/);
  });

  it('filters inclusive kill-time bounds and normalizes NA region without mutating reports', () => {
    expect(
      selectRankingReports(
        reports,
        { ...filters, region: 'us', minDuration: '4:00', maxDuration: '6:00' },
        'rank'
      ).map((entry) => entry.rank)
    ).toEqual([1, 3]);
    expect(reports.map((report) => report.duration)).toEqual([240000, 300000, 360000]);
  });

  it('includes the whole final local calendar day and excludes the next day', () => {
    const selected = selectRankingReports(
      reports,
      {
        ...filters,
        fromDate: '2026-10-21',
        toDate: '2026-10-21'
      },
      'rank'
    );
    expect(selected.map((entry) => entry.rank)).toEqual([2]);
  });

  it('sorts without losing original ranks and puts missing values last', () => {
    expect(
      selectRankingReports([...reports, {}], filters, 'performance').map((entry) => entry.rank)
    ).toEqual([2, 1, 3, 4]);
    expect(selectRankingReports(reports, filters, 'date').map((entry) => entry.rank)).toEqual([
      3, 2, 1
    ]);
    expect(selectRankingReports(reports, filters, 'duration').map((entry) => entry.rank)).toEqual([
      1, 2, 3
    ]);
    expect(selectRankingReports([{}], { ...filters, minDuration: '1' }, 'rank')).toEqual([]);
    expect(selectRankingReports(reports, { ...filters, maxDuration: 'invalid' }, 'rank')).toEqual(
      []
    );
  });

  it('summarizes only provided reports with correct medians and zero performance', () => {
    expect(summarizeRankingReports(reports)).toEqual({
      count: 3,
      bestPerformance: 200,
      medianDuration: 300000
    });
    expect(summarizeRankingReports(reports.slice(0, 2)).medianDuration).toBe(270000);
    expect(summarizeRankingReports(reports.slice(2)).bestPerformance).toBe(0);
    expect(summarizeRankingReports([])).toEqual({
      count: 0,
      bestPerformance: null,
      medianDuration: null
    });
    expect(formatRankingDuration(270000)).toBe('4:30');
    expect(formatRankingDuration(undefined)).toBe('N/A');
  });

  it('links to the correct edition, fight and known actor without inventing a source', () => {
    expect(
      getRankingReportLink(
        { reportId: 'AbC', fights: [{ fightId: 3 }], players: [{ playerId: 8 }] },
        'anniversary'
      )
    ).toBe('https://fresh.warcraftlogs.com/reports/AbC#fight=3&source=8');
    expect(getRankingReportLink({ reportId: 'AbC', players: [{ playerId: 0 }] }, 'era')).toBe(
      'https://vanilla.warcraftlogs.com/reports/AbC'
    );
    expect(getRankingReportLink({ reportId: 'AbC' }, 'mistsofpandaria')).toContain(
      'classic.warcraftlogs.com'
    );
    expect(getRankingReportLink({ reportId: 'AbC' }, 'retail')).toContain('www.warcraftlogs.com');
  });

  it('preserves player identity in analyzer links when rankings do not include source IDs', () => {
    const link = getRotationAnalyzerLink({
      reportId: 'ReportA',
      fights: [{ fightId: 3 }],
      players: [{ playerId: 0, name: 'Alice' }]
    });
    const params = new URLSearchParams(link!.slice(1));
    expect(params.get('playerName')).toBe('Alice');
    expect(params.has('sourceId')).toBe(false);
    expect(params.get('fightId')).toBe('3');
    expect(params.get('autoAnalyze')).toBe('1');
    expect(getRotationAnalyzerLink({ reportId: ' ' })).toBeNull();
  });
});

describe('appendRankingWindow', () => {
  const report = (reportId: string, name: string) => ({
    reportId,
    title: reportId,
    fights: [{ fightId: 1 }],
    players: [{ playerId: 0, name }]
  });
  const page = (reports: ReturnType<typeof report>[], nextOffset: number | null, updated: string) =>
    ({
      specSlug: 'retribution-paladin',
      bossSlug: 'onyxia',
      difficulty: 'normal',
      metric: 'dps',
      updated,
      isDirty: false,
      percentile: null,
      reports,
      nextOffset
    }) as unknown as SpecRankingData;

  it('appends in rank order, skips rows already loaded and keeps the first window timestamp', () => {
    const merged = appendRankingWindow(
      page([report('A', 'One'), report('B', 'Two')], 2, 'first'),
      page([report('B', 'Two'), report('C', 'Three')], 4, 'second')
    );
    expect(merged.reports.map((row) => row.reportId)).toEqual(['A', 'B', 'C']);
    expect(merged.updated).toBe('first');
    expect(merged.nextOffset).toBe(4);
  });

  it('clears nextOffset when the last window arrives', () => {
    const merged = appendRankingWindow(
      page([report('A', 'One')], 1, 'first'),
      page([report('B', 'Two')], null, 'second')
    );
    expect(merged.nextOffset).toBeNull();
  });
});

describe('getPerformanceLabel', () => {
  it('shows output, parse, rank and the rank share of all parses', () => {
    expect(
      getPerformanceLabel(455.29, 'DPS', 72, {
        parseRank: 515,
        parseRankApproximate: true,
        parseTotal: 1841
      })
    ).toBe('455 DPS (72, ~515 Top 28%)');
    expect(getPerformanceLabel(2116, 'HPS', 91, { parseRank: 151, parseTotal: 1841 })).toBe(
      '2,116 HPS (91, #151 Top 9%)'
    );
    expect(getPerformanceLabel(900, 'DPS', 100, { parseRank: 1, parseTotal: 5000 })).toBe(
      '900 DPS (100, #1 Top 1%)'
    );
  });

  it('floors the parse like Warcraft Logs and leaves out missing parts', () => {
    expect(getPerformanceLabel(10, 'DPS', 99.9)).toBe('10 DPS (99)');
    expect(getPerformanceLabel(10, 'DPS', 50, { parseRank: 3 })).toBe('10 DPS (50, #3)');
    expect(getPerformanceLabel(10, 'DPS', 50, { parseRank: null, parseTotal: 9 })).toBe(
      '10 DPS (50)'
    );
  });

  it('shows only the output when the parse is unknown', () => {
    for (const value of [null, undefined, NaN, -1, 101, '90'])
      expect(getPerformanceLabel(455, 'DPS', value)).toBe('455 DPS');
    expect(getPerformanceLabel(undefined, 'DPS', null)).toBe('0 DPS');
  });
});

describe('getPerformanceUnit', () => {
  it('uses HPS for healers and hps rankings, DPS otherwise', () => {
    expect(getPerformanceUnit('heal')).toBe('HPS');
    expect(getPerformanceUnit(undefined, 'hps')).toBe('HPS');
    expect(getPerformanceUnit('tank')).toBe('DPS');
    expect(getPerformanceUnit('mdps', 'dps')).toBe('DPS');
    expect(getPerformanceUnit()).toBe('DPS');
  });
});

describe('getParseTier', () => {
  it('uses the Warcraft Logs colour bands on the rounded-down parse', () => {
    const cases: [number, string][] = [
      [0, 'gray'],
      [24.9, 'gray'],
      [25, 'green'],
      [49.9, 'green'],
      [50, 'blue'],
      [74.9, 'blue'],
      [75, 'purple'],
      [94.9, 'purple'],
      [95, 'orange'],
      [98.9, 'orange'],
      [99, 'pink'],
      [99.99, 'pink'],
      [100, 'gold']
    ];
    for (const [parse, tier] of cases) expect(getParseTier(parse), String(parse)).toBe(tier);
  });

  it('has no band for an unknown parse', () => {
    for (const value of [null, undefined, NaN, -1, 101, '90'])
      expect(getParseTier(value)).toBeNull();
  });
});
