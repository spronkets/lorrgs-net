import { expect, it } from 'vitest';
import { analyzerLinks, type AnalyzedFight } from './analyzerLinks';

const fight = { reportCode: 'AbC12', fightId: 42, sourceId: 7 };
const urls = (edition: string, value: AnalyzedFight = fight) =>
  Object.fromEntries(analyzerLinks(value, edition).map((link) => [link.site, link.url]));

it('links a Retail fight to Warcraft Logs, lorrgs.io, WoWAnalyzer and Wipefest', () => {
  expect(urls('retail')).toEqual({
    warcraftlogs: 'https://www.warcraftlogs.com/reports/AbC12#fight=42&source=7',
    lorrgs: 'https://lorrgs.io/user_report?report_id=AbC12',
    wowanalyzer: 'https://wowanalyzer.com/report/AbC12/42/7',
    wipefest: 'https://www.wipefest.gg/report/AbC12/fight/42?gameVersion=warcraft-live'
  });
});

it('links each Classic edition to the sites that read it', () => {
  expect(urls('anniversary')).toEqual({
    warcraftlogs: 'https://fresh.warcraftlogs.com/reports/AbC12#fight=42&source=7',
    wipefest: 'https://www.wipefest.gg/report/AbC12/fight/42?gameVersion=warcraft-fresh',
    parseforge: 'https://parseforge.gg/analyze/AbC12'
  });
  expect(urls('mop')).toEqual({
    warcraftlogs: 'https://classic.warcraftlogs.com/reports/AbC12#fight=42&source=7',
    wipefest: 'https://www.wipefest.gg/report/AbC12/fight/42?gameVersion=warcraft-classic'
  });
  expect(Object.keys(urls('era'))).toEqual(['warcraftlogs', 'parseforge']);
  expect(urls('classic_sod').warcraftlogs).toBe(
    'https://sod.warcraftlogs.com/reports/AbC12#fight=42&source=7'
  );
  expect(Object.keys(urls('forever'))).toEqual(['warcraftlogs', 'lorrgs']);
});

it('leaves out a missing fight or player', () => {
  expect(urls('retail', { reportCode: ' AbC12 ', fightId: null, sourceId: 7 })).toEqual({
    warcraftlogs: 'https://www.warcraftlogs.com/reports/AbC12#source=7',
    lorrgs: 'https://lorrgs.io/user_report?report_id=AbC12',
    wowanalyzer: 'https://wowanalyzer.com/report/AbC12',
    wipefest: 'https://www.wipefest.gg/report/AbC12?gameVersion=warcraft-live'
  });
  expect(urls('retail', { reportCode: 'AbC12', fightId: 3, sourceId: null }).warcraftlogs).toBe(
    'https://www.warcraftlogs.com/reports/AbC12#fight=3'
  );
  expect(analyzerLinks({ reportCode: ' ', fightId: 1, sourceId: 1 }, 'retail')).toEqual([]);
});
