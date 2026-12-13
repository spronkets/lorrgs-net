import { render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import type { SurvivalBreakdown } from '../../models/PlayerBreakdown';
import SurvivalPanel from './SurvivalPanel.svelte';

const survival: SurvivalBreakdown = {
  damageTaken: 12000,
  healingReceived: 8000,
  damageTakenByAbility: [
    {
      ability: 'Deep Breath',
      spellId: 2,
      source: 'Onyxia',
      hits: 1,
      amount: 5000,
      absorbed: 200,
      rule: 'avoidable',
      tip: 'Leave the breath path.'
    },
    {
      ability: 'Flame Breath',
      spellId: 3,
      source: 'Onyxia',
      hits: 2,
      amount: 1500,
      absorbed: 0,
      rule: 'avoidable-unless-role',
      tip: null
    },
    {
      ability: 'Hurtful Strike',
      spellId: 10,
      source: 'Gruul',
      hits: 1,
      amount: 900,
      absorbed: 0,
      rule: 'soak',
      tip: null
    },
    {
      ability: 'Melee',
      spellId: 1,
      source: 'Onyxia',
      hits: 9,
      amount: 4600,
      absorbed: 0,
      rule: null,
      tip: null
    }
  ],
  avoidableHits: 3,
  avoidableDamage: 6700,
  damageTakenForOthers: 900,
  deaths: [
    {
      seconds: 95,
      killingAbility: 'Deep Breath',
      killer: 'Onyxia',
      events: [
        {
          seconds: 90,
          kind: 'damage',
          ability: 'Melee',
          source: 'Onyxia',
          amount: 400,
          healthPercent: 50
        },
        {
          seconds: 92,
          kind: 'heal',
          ability: 'Flash of Light',
          source: 'Healer',
          amount: 300,
          healthPercent: null
        }
      ],
      defensivesAvailable: ['Divine Shield'],
      externalsActive: ['Pain Suppression']
    },
    {
      seconds: 140,
      killingAbility: null,
      killer: null,
      events: [],
      defensivesAvailable: [],
      externalsActive: []
    }
  ],
  defensives: [{ seconds: 30, spellId: 7, ability: 'Divine Protection' }],
  externalsGiven: [{ seconds: 40, spellId: 8, ability: 'Blessing of Protection', player: 'Mage' }],
  externalsReceived: [],
  healingItems: [
    {
      seconds: 60,
      spellId: 6,
      ability: 'Master Healthstone',
      kind: 'Healthstone',
      healed: 2080,
      healthPercentBefore: 31.4
    },
    {
      seconds: 70,
      spellId: 11,
      ability: 'Super Healing Potion',
      kind: 'Healing potion',
      healed: 0,
      healthPercentBefore: null
    }
  ]
};

it('sums up damage taken, avoidable hits, soaks and deaths', () => {
  render(SurvivalPanel, { survival });
  expect(screen.getByText('12.0k')).toBeInTheDocument();
  expect(screen.getByText('6,700 (3 hits)')).toBeInTheDocument();
  expect(screen.getByText('Avoidable damage').parentElement).toHaveClass('bad');
  expect(screen.getByText('Deaths').parentElement).toHaveClass('bad');
});

it('recaps each death with what was still available', () => {
  render(SurvivalPanel, { survival });
  const death = screen.getByRole('region', { name: 'Death at 1:35' });
  expect(within(death).getByRole('heading')).toHaveTextContent(
    'Died at 1:35 to Deep Breath (Onyxia)'
  );
  expect(death).toHaveTextContent(
    'Defensives still available: Divine Shield. Active on them: Pain Suppression.'
  );
  expect(
    within(death).getByRole('rowheader', { name: 'Flash of Light' }).closest('tr')
  ).toHaveTextContent('+300');
  expect(within(death).getByRole('rowheader', { name: 'Melee' }).closest('tr')).toHaveTextContent(
    '50%'
  );
  const second = screen.getByRole('region', { name: 'Death at 2:20' });
  expect(within(second).getByRole('heading')).toHaveTextContent(/^Died at 2:20$/);
  expect(second).toHaveTextContent('No known defensive was available.');
  expect(within(second).queryByRole('table')).not.toBeInTheDocument();
});

it('marks damage by the encounter rules with their tips', () => {
  render(SurvivalPanel, { survival });
  const table = screen.getByRole('region', { name: 'Damage taken by ability' });
  const breath = within(table).getByRole('rowheader', { name: 'Deep Breath' }).closest('tr')!;
  expect(breath).toHaveClass('avoidable');
  expect(breath).toHaveTextContent('Avoidable');
  expect(within(table).getByText('Leave the breath path.')).toBeInTheDocument();
  expect(
    within(table).getByRole('rowheader', { name: 'Flame Breath' }).closest('tr')
  ).toHaveTextContent('Avoidable for your role');
  expect(
    within(table).getByRole('rowheader', { name: 'Hurtful Strike' }).closest('tr')
  ).toHaveTextContent('Soak');
});

it('lists defensives, externals and healing items', () => {
  render(SurvivalPanel, { survival });
  expect(screen.getByRole('region', { name: 'Defensives used' })).toHaveTextContent(
    'Divine Protection0:30'
  );
  expect(screen.getByRole('region', { name: 'Externals given' })).toHaveTextContent(
    '0:40 · on Mage'
  );
  expect(screen.getByRole('region', { name: 'Externals received' })).toHaveTextContent('None.');
  const items = screen.getByRole('region', { name: 'Healthstones and healing items' });
  expect(items).toHaveTextContent('1:00 · Healthstone · +2,080 at 31% health');
  expect(items).toHaveTextContent('1:10 · Healing potion');
});

it('explains a log without survival data and empty lists', () => {
  const { unmount } = render(SurvivalPanel, { survival: null });
  expect(
    screen.getByText('This log has no damage taken, deaths or defensives for the player.')
  ).toBeInTheDocument();
  unmount();
  render(SurvivalPanel, {
    survival: {
      ...survival,
      damageTakenByAbility: [],
      deaths: [],
      healingItems: [],
      avoidableHits: 0
    }
  });
  expect(screen.getByText('No damage taken.')).toBeInTheDocument();
  expect(screen.getByText('None used.')).toBeInTheDocument();
  expect(screen.getByText('Avoidable damage').parentElement).not.toHaveClass('bad');
});

it('leaves out rule-based figures for fights without rules', () => {
  render(SurvivalPanel, {
    survival: {
      ...survival,
      encounterRules: false,
      damageTakenForOthers: 0,
      damageTakenByAbility: survival.damageTakenByAbility.map((row) => ({
        ...row,
        rule: null,
        tip: null
      }))
    }
  });
  expect(screen.queryByText('Avoidable damage')).not.toBeInTheDocument();
  expect(screen.queryByText('Taken for others')).not.toBeInTheDocument();
  expect(screen.queryByRole('columnheader', { name: 'Rule' })).not.toBeInTheDocument();
  expect(screen.getByText(/has no avoidable or soak rules/)).toBeInTheDocument();
});
