import { warcraftLogsHost } from './rankingUtils';

export type AnalyzerSite = 'warcraftlogs' | 'lorrgs' | 'wowanalyzer' | 'wipefest' | 'parseforge';

export interface AnalyzerLink {
  site: AnalyzerSite;
  name: string;
  url: string;
}

export interface AnalyzedFight {
  reportCode: string;
  fightId: number | null;
  sourceId: number | null;
}

/** Wipefest's game version for each edition it covers. */
const WIPEFEST_VERSIONS: Record<string, string> = {
  retail: 'warcraft-live',
  mistsofpandaria: 'warcraft-classic',
  mop: 'warcraft-classic',
  anniversary: 'warcraft-fresh'
};

/** Editions lorrgs.io loads reports for. */
const LORRGS_EDITIONS = new Set(['retail', 'forever']);

/** Editions ParseForge reads (Classic Era, Season of Discovery and The Burning Crusade). */
const PARSEFORGE_EDITIONS = new Set(['era', 'classic_sod', 'hardcore', 'anniversary']);

/** Links to the same fight on other analyzer sites, for the ones that support the edition. */
export function analyzerLinks(fight: AnalyzedFight, edition: string): AnalyzerLink[] {
  const code = encodeURIComponent(fight.reportCode.trim());
  if (!code) return [];
  const key = edition.toLowerCase();
  const fightId = fight.fightId && fight.fightId > 0 ? fight.fightId : null;
  const sourceId = fight.sourceId && fight.sourceId > 0 ? fight.sourceId : null;

  const params = new URLSearchParams();
  if (fightId) params.set('fight', String(fightId));
  if (sourceId) params.set('source', String(sourceId));
  const links: AnalyzerLink[] = [
    {
      site: 'warcraftlogs',
      name: 'Warcraft Logs',
      url: `https://${warcraftLogsHost(key)}.warcraftlogs.com/reports/${code}${params.size ? `#${params}` : ''}`
    }
  ];
  if (LORRGS_EDITIONS.has(key)) {
    links.push({
      site: 'lorrgs',
      name: 'lorrgs.io',
      url: `https://lorrgs.io/user_report?report_id=${code}`
    });
  }
  if (key === 'retail') {
    const path = [code, fightId, fightId && sourceId].filter(Boolean).join('/');
    links.push({
      site: 'wowanalyzer',
      name: 'WoWAnalyzer',
      url: `https://wowanalyzer.com/report/${path}`
    });
  }
  const version = WIPEFEST_VERSIONS[key];
  if (version) {
    links.push({
      site: 'wipefest',
      name: 'Wipefest',
      url: `https://www.wipefest.gg/report/${code}${fightId ? `/fight/${fightId}` : ''}?gameVersion=${version}`
    });
  }
  if (PARSEFORGE_EDITIONS.has(key)) {
    links.push({
      site: 'parseforge',
      name: 'ParseForge',
      url: `https://parseforge.gg/analyze/${code}`
    });
  }
  return links;
}
