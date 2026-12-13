import { fireEvent, render, screen, waitFor, within } from '@testing-library/svelte';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as API from '../lib/api';
import RotationAnalyzerPage from './RotationAnalyzerPage.svelte';
import { breakdownFixture } from '../lib/testing/breakdownFixture';

vi.mock('chart.js', () => ({
  Chart: class {
    static register() {}
    destroy() {}
  },
  Filler: {},
  Legend: {},
  LineController: {},
  LineElement: {},
  LinearScale: {},
  PointElement: {},
  Tooltip: {}
}));

vi.mock('../lib/api', () => ({
  lookupReport: vi.fn(),
  analyzeRotation: vi.fn()
}));

beforeEach(() => {
  vi.mocked(API.analyzeRotation).mockResolvedValue({ notes: [], abilitySummary: [] });
  window.history.replaceState(
    {},
    '',
    '?page=rotation&reportCode=ReportA&fightId=3&playerName=Alice&autoAnalyze=1'
  );
});

afterEach(() => {
  vi.restoreAllMocks();
  vi.clearAllMocks();
  window.history.replaceState({}, '', '/');
});

function lookup(actors: { id: number; name: string }[]) {
  vi.mocked(API.lookupReport).mockResolvedValue({
    reportData: { report: { fights: [{ id: 3, name: 'Boss' }], masterData: { actors } } }
  });
}

describe('ranking to rotation player selection', () => {
  it('analyzes the named ranking player, not the first actor in the report', async () => {
    lookup([
      { id: 1, name: 'SomeoneElse' },
      { id: 8, name: 'Alice' }
    ]);
    render(RotationAnalyzerPage);
    await waitFor(() =>
      expect(API.analyzeRotation).toHaveBeenCalledWith(
        expect.objectContaining({ reportCode: 'ReportA', fightId: 3, sourceId: 8 })
      )
    );
  });

  it('stops auto-analysis and warns when the player name is ambiguous', async () => {
    lookup([
      { id: 1, name: 'Alice' },
      { id: 8, name: 'Alice' }
    ]);
    const warning = vi.spyOn(console, 'warn').mockImplementation(() => {});
    render(RotationAnalyzerPage);
    await screen.findByText(
      'Could not uniquely resolve Alice in this report. Select the player manually.'
    );
    expect(API.analyzeRotation).not.toHaveBeenCalled();
    expect(warning).toHaveBeenCalled();
  });
});

it('validates manual lookup and analysis inputs, then shows the player breakdown', async () => {
  window.history.replaceState({}, '', '/');
  render(RotationAnalyzerPage, { edition: 'forever' });

  await fireEvent.click(screen.getByRole('button', { name: 'Lookup Report' }));
  expect(await screen.findByText('Enter a Warcraft Logs report code first.')).toBeInTheDocument();
  expect(API.lookupReport).not.toHaveBeenCalled();

  await fireEvent.input(screen.getByPlaceholderText('e.g. abcDEF123xyz'), {
    target: { value: '  ReportB  ' }
  });
  vi.mocked(API.lookupReport).mockResolvedValue({
    reportData: {
      report: {
        fights: [
          { id: 3, name: 'Boss' },
          { id: 4, name: 'Second Boss' }
        ],
        masterData: { actors: [{ id: 8, name: 'Alice', subType: 'Hunter' }] }
      }
    }
  });
  await fireEvent.click(screen.getByRole('button', { name: 'Lookup Report' }));
  await fireEvent.click(await screen.findByRole('button', { name: 'Fight' }));
  await fireEvent.click(await screen.findByRole('option', { name: 'Second Boss (ID 4)' }));
  expect(API.lookupReport).toHaveBeenCalledWith('ReportB');

  await fireEvent.change(screen.getByLabelText('Player'), { target: { value: '8' } });
  vi.mocked(API.analyzeRotation).mockResolvedValue({
    playerName: 'Alice',
    roleHint: 'dps',
    specHint: 'Hunter',
    fightName: 'Second Boss',
    fightDurationSeconds: 125,
    parsePercentile: 99,
    breakdown: {
      ...breakdownFixture(),
      character: {
        ...breakdownFixture().character!,
        specName: 'Beast Mastery',
        race: 'Orc',
        raceAbility: 'Blood Fury',
        faction: 'Horde',
        factionSource: 'racial'
      }
    }
  });
  await fireEvent.click(screen.getByRole('button', { name: 'Analyze Rotation' }));

  expect(await screen.findByRole('heading', { name: 'Alice' })).toBeInTheDocument();
  const identity = screen.getByRole('heading', { name: 'Alice' }).nextElementSibling!;
  expect(identity.textContent?.replace(/\s+/g, ' ').trim()).toBe(
    'Beast Mastery Hunter · Orc · Horde · Second Boss · 2:05'
  );
  expect(within(identity as HTMLElement).getByText('Horde')).toHaveClass('faction-name', 'horde');
  expect(screen.getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true');
  expect(screen.getByText('Parse').previousElementSibling).toHaveTextContent('99');
  expect(screen.getByRole('link', { name: 'Warcraft Logs' })).toHaveAttribute(
    'href',
    'https://forever.warcraftlogs.com/reports/ReportB#fight=4&source=8'
  );
  expect(screen.getByRole('link', { name: 'lorrgs.io' })).toHaveAttribute(
    'href',
    'https://lorrgs.io/user_report?report_id=ReportB'
  );
  expect(screen.queryByRole('link', { name: 'WoWAnalyzer' })).not.toBeInTheDocument();
  expect(API.analyzeRotation).toHaveBeenCalledWith(
    expect.objectContaining({
      reportCode: 'ReportB',
      fightId: 4,
      sourceId: 8,
      includeBreakdown: true
    })
  );
});

it('handles lookup failures and reports an empty report without attempting analysis', async () => {
  window.history.replaceState({}, '', '/');
  render(RotationAnalyzerPage);
  await fireEvent.input(screen.getByPlaceholderText('e.g. abcDEF123xyz'), {
    target: { value: 'Broken' }
  });
  vi.mocked(API.lookupReport).mockRejectedValueOnce('offline');
  await fireEvent.click(screen.getByRole('button', { name: 'Lookup Report' }));
  expect(await screen.findByText('Failed to lookup report')).toBeInTheDocument();
  expect(screen.queryByLabelText('Fight')).not.toBeInTheDocument();

  vi.mocked(API.lookupReport).mockResolvedValueOnce({});
  await fireEvent.click(screen.getByRole('button', { name: 'Lookup Report' }));
  await fireEvent.click(screen.getByRole('button', { name: 'Analyze Rotation' }));
  expect(await screen.findByText('Select a player to analyze.')).toBeInTheDocument();
  expect(API.analyzeRotation).not.toHaveBeenCalled();
});

it('resolves linked actors by explicit ID, applies query filters, and explains a missing breakdown', async () => {
  window.history.replaceState(
    {},
    '',
    '/?reportCode=ReportC&fightId=404&sourceId=8&parsePercentile=88&itemLevel=515&autoAnalyze=1'
  );
  lookup([
    { id: 1, name: 'Other' },
    { id: 8, name: 'Alice' }
  ]);
  vi.mocked(API.analyzeRotation).mockResolvedValue({
    playerName: 'Alice',
    roleHint: 'healer',
    specHint: 'Holy',
    fightName: 'Boss',
    fightDurationSeconds: 60
  });

  render(RotationAnalyzerPage);

  expect(
    await screen.findByText('The analysis came back without a breakdown. Try again.')
  ).toBeInTheDocument();
  expect(API.analyzeRotation).toHaveBeenCalledWith({
    reportCode: 'ReportC',
    fightId: 3,
    sourceId: 8,
    parsePercentile: 88,
    itemLevel: 515,
    autoResolveParsePercentile: true,
    eventLimit: 5000,
    includeBreakdown: true,
    edition: 'retail'
  });
});

it('skips auto lookup without a report code and reports an unresolved linked player', async () => {
  window.history.replaceState({}, '', '/?page=rotation');
  render(RotationAnalyzerPage);
  expect(API.lookupReport).not.toHaveBeenCalled();

  window.history.replaceState({}, '', '/?reportCode=ReportD&sourceId=999');
  lookup([{ id: 8, name: 'Alice' }]);
  const warning = vi.spyOn(console, 'warn').mockImplementation(() => {});
  render(RotationAnalyzerPage);
  expect(
    await screen.findByText(
      'The linked player was not found in this report. Select the player manually.'
    )
  ).toBeInTheDocument();
  expect(API.analyzeRotation).not.toHaveBeenCalled();
  expect(warning).toHaveBeenCalled();
});

it('reports analysis failures and clears the previous result', async () => {
  lookup([{ id: 8, name: 'Alice' }]);
  vi.mocked(API.analyzeRotation).mockResolvedValueOnce({
    playerName: 'Alice',
    roleHint: 'dps',
    specHint: 'Hunter',
    fightName: 'Boss',
    fightDurationSeconds: 60,
    breakdown: breakdownFixture()
  });
  render(RotationAnalyzerPage);
  expect(await screen.findByRole('heading', { name: 'Alice' })).toBeInTheDocument();

  vi.mocked(API.analyzeRotation).mockRejectedValueOnce(new Error('Warcraft Logs is down'));
  await fireEvent.click(screen.getByRole('button', { name: 'Analyze Rotation' }));
  expect(await screen.findByText('Warcraft Logs is down')).toBeInTheDocument();
  expect(screen.queryByRole('heading', { name: 'Alice' })).not.toBeInTheDocument();

  vi.mocked(API.analyzeRotation).mockRejectedValueOnce('failed');
  await fireEvent.click(screen.getByRole('button', { name: 'Analyze Rotation' }));
  expect(await screen.findByText('Failed to analyze rotation')).toBeInTheDocument();
});

it('uses the edition the log was recorded in, not the one selected in the app', async () => {
  lookup([{ id: 8, name: 'Alice' }]);
  vi.mocked(API.analyzeRotation).mockResolvedValue({
    playerName: 'Alice',
    roleHint: 'dps',
    specHint: 'Hunter',
    fightName: 'Boss',
    fightDurationSeconds: 60,
    breakdown: breakdownFixture() // recorded in Forever
  });

  render(RotationAnalyzerPage, { edition: 'era' });

  expect(await screen.findByRole('link', { name: 'Warcraft Logs' })).toHaveAttribute(
    'href',
    expect.stringMatching(/^https:\/\/forever\.warcraftlogs\.com\//)
  );
  await fireEvent.click(screen.getByRole('tab', { name: 'Abilities' }));
  for (const link of screen
    .getAllByRole('link')
    .filter((a) => a.getAttribute('href')?.includes('wowhead'))) {
    expect(link.getAttribute('href')).toMatch(/^https:\/\/www\.wowhead\.com\/forever\//);
  }
});

it('looks the report up on Enter and gives fights without a portrait the skull icon', async () => {
  window.history.replaceState({}, '', '/');
  vi.mocked(API.lookupReport).mockResolvedValue({
    reportData: {
      report: {
        fights: [{ id: 2, name: 'Onyxian Warder' }],
        masterData: { actors: [{ id: 8, name: 'Alice', subType: 'Hunter' }] }
      }
    }
  });
  render(RotationAnalyzerPage, { edition: 'forever' });
  await fireEvent.input(screen.getByPlaceholderText('e.g. abcDEF123xyz'), {
    target: { value: 'ReportC' }
  });
  await fireEvent.submit(screen.getByRole('form', { name: 'Report, fight and player' }));
  expect(API.lookupReport).toHaveBeenCalledWith('ReportC');

  const fight = await screen.findByRole('button', { name: 'Fight' });
  expect(fight.querySelector('img')).toBeNull();
  expect(fight.querySelector('svg')).not.toBeNull();
  // the lookup button steps back once a report is loaded; analyzing is the next step
  expect(screen.getByRole('button', { name: 'Lookup Report' })).toHaveAttribute(
    'data-tone',
    'secondary'
  );
  expect(screen.getByRole('button', { name: 'Analyze Rotation' })).toHaveAttribute(
    'data-tone',
    'primary'
  );
});
