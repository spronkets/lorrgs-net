import { fireEvent, render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import type { RaidMechanics } from '../../models/PlayerBreakdown';
import RaidMechanicsPanel from './RaidMechanicsPanel.svelte';
import RaidAuditPanel from './RaidAuditPanel.svelte';

const mechanics: RaidMechanics = {
  rules: [
    {
      kind: 'avoidable',
      ability: 'Rain of Fire',
      role: null,
      tip: 'Move out of the Rain of Fire.',
      hits: [
        { seconds: 20, player: 'Mage', className: 'Mage', amount: 1500 },
        { seconds: 30, player: 'Mage', className: 'Mage', amount: 1500 },
        { seconds: 100, player: 'Priest', className: 'Priest', amount: 2000 }
      ]
    },
    { kind: 'avoidable-unless-role', ability: 'War Stomp', role: 'tank', tip: null, hits: [] },
    {
      kind: 'soak',
      ability: 'Hurtful Strike',
      role: null,
      tip: null,
      hits: [{ seconds: 10, player: 'Warrior', className: 'Warrior', amount: 5000 }]
    }
  ],
  deaths: [
    { seconds: 60, player: 'Priest', className: 'Priest', killingAbility: 'Rain of Fire' },
    { seconds: 90, player: 'Mage', className: null, killingAbility: null }
  ],
  consumables: [
    { seconds: 5, player: 'Mage', className: 'Mage', ability: 'Haste', kind: 'Potion' },
    {
      seconds: 70,
      player: 'Priest',
      className: 'Priest',
      ability: 'Master Healthstone',
      kind: 'Healthstone'
    }
  ],
  tanks: ['Warrior']
};

const finding = (text: RegExp) => screen.getByText(text).closest('details')!;

it('summarises each mechanic with per-player totals and events', () => {
  render(RaidMechanicsPanel, { mechanics });
  expect(screen.getByText('Used 1 potions and runes.')).toBeInTheDocument();
  expect(screen.getByText('Used healthstones 1 times.')).toBeInTheDocument();
  expect(screen.getByText('Died 2 times: Rain of Fire ×1, unknown causes ×1.')).toHaveClass('bad');
  const rain = finding(/Players were hit by Rain of Fire 3 times, taking 5,000 avoidable damage/);
  expect(within(rain).getByRole('rowheader', { name: 'Mage' }).closest('tr')).toHaveTextContent(
    'Mage23,000'
  );
  expect(within(rain).getByRole('rowheader', { name: 'Mage' })).toHaveClass('class-name', 'mage');
  expect(within(rain).getByText('Move out of the Rain of Fire.')).toBeInTheDocument();
  expect(within(rain).getByText('1:40 Priest hit by Rain of Fire (2,000)')).toBeInTheDocument();
  expect(
    within(finding(/Non-tanks were hit by War Stomp 0 times/)).getByText('None.')
  ).toBeInTheDocument();
  expect(
    finding(/Soaked Hurtful Strike 1 times, taking 5,000 for the raid/).querySelector('summary')
  ).not.toHaveClass('bad');
  expect(within(finding(/^Died/)).getByText('1:30 Mage died')).toBeInTheDocument();
  expect(screen.getByText('Tanks this fight: Warrior.')).toBeInTheDocument();
});

it('leaves out what happened after the chosen death', async () => {
  render(RaidMechanicsPanel, { mechanics });
  await fireEvent.change(screen.getByRole('combobox'), { target: { value: '1' } });
  expect(screen.getByText('Died 1 times: Rain of Fire ×1.')).toBeInTheDocument();
  expect(screen.getByText(/hit by Rain of Fire 2 times, taking 3,000/)).toBeInTheDocument();
  expect(screen.getByText('Used healthstones 0 times.')).toBeInTheDocument();
  expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual([
    'the whole fight',
    '1 death',
    '2 deaths'
  ]);
});

it('explains a fight without rules or deaths', () => {
  render(RaidMechanicsPanel, { mechanics: { rules: [], deaths: [], consumables: [], tanks: [] } });
  expect(screen.getByText(/has no avoidable or soak rules/)).toBeInTheDocument();
  expect(screen.getByText('Nobody died.')).toBeInTheDocument();
  expect(screen.queryByRole('combobox')).not.toBeInTheDocument();
  expect(screen.queryByText(/Tanks this fight/)).not.toBeInTheDocument();
});

it('switches between mechanics, players, timeline and preparation views', async () => {
  render(RaidAuditPanel, { rows: [], mechanics, edition: 'anniversary' });
  const view = (name: string) => screen.getByRole('button', { name });
  expect(screen.getByRole('region', { name: 'Raid mechanics' })).toBeInTheDocument();
  expect(view('Mechanics')).toHaveAttribute('aria-pressed', 'true');

  await fireEvent.change(screen.getByRole('combobox'), { target: { value: '1' } });
  expect(screen.getByText(/hit by Rain of Fire 2 times/)).toBeInTheDocument();

  await fireEvent.click(view('Players'));
  expect(screen.getByRole('listitem', { name: 'Priest' })).toHaveTextContent(
    'Deaths 1:00 Rain of Fire'
  );
  expect(screen.getByRole('listitem', { name: 'Mage' })).toHaveTextContent(
    'Avoidable hits 2 (3,000)'
  );

  await fireEvent.click(view('Timeline'));
  const timeline = screen.getByRole('list', { name: 'Raid timeline' });
  expect(within(timeline).getAllByRole('listitem')).toHaveLength(5);

  await fireEvent.click(view('Preparation'));
  expect(screen.getByRole('heading', { name: 'Preparation' })).toBeInTheDocument();
  expect(screen.getByText('This log has no pull information for the raid.')).toBeInTheDocument();
  expect(screen.queryByRole('combobox')).not.toBeInTheDocument();
});

it('shows its own death limit control only when asked', () => {
  render(RaidMechanicsPanel, { mechanics, deathLimit: 1, showLimit: false });
  expect(screen.queryByRole('combobox')).not.toBeInTheDocument();
  expect(screen.getByText('Died 1 times: Rain of Fire ×1.')).toBeInTheDocument();
});
