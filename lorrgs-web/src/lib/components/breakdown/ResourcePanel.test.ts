import { render, screen, within } from '@testing-library/svelte';
import { beforeEach, expect, it, vi } from 'vitest';
import ResourcePanel from './ResourcePanel.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';
import { FakeChart } from '../../testing/chartMock';

vi.mock('chart.js', async () => (await import('../../testing/chartMock')).chartModuleMock);

beforeEach(() => {
  FakeChart.created = [];
});

it('shows each resource with its levels, a chart with consumables marked, and spend and gain tables', () => {
  const fixture = breakdownFixture();
  render(ResourcePanel, {
    resources: fixture.resources,
    consumables: fixture.consumables.inFight,
    duration: 120
  });

  const mana = screen.getByRole('region', { name: 'Mana' });
  expect(within(mana).getByText('Lowest', { selector: 'dt' }).nextElementSibling).toHaveTextContent(
    '0'
  );
  expect(within(mana).getByText('Wasted', { selector: 'dt' }).nextElementSibling).toHaveTextContent(
    '120'
  );
  expect(
    within(mana).getByRole('img', { name: /Mana before and after each cast/ })
  ).toBeInTheDocument();
  expect(within(mana).getByText(/Dashed: Restore Mana at 1:00/)).toBeInTheDocument();
  expect(within(mana).getByRole('table', { name: 'Spent by ability' })).toHaveTextContent(
    'Aimed Shot51,550310'
  );
  const gains = within(mana).getByRole('table', { name: 'Gained by source' });
  expect(gains).toHaveTextContent('Restore Mana11,800–');
  expect(gains).toHaveTextContent('Judgement of Wisdom12820120');
  expect(FakeChart.created).toHaveLength(1);
  expect(FakeChart.created[0].config.options?.scales?.y).toMatchObject({ max: 4320 });

  const comboPoints = screen.getByRole('region', { name: 'Combo Points' });
  expect(within(comboPoints).queryByRole('img')).not.toBeInTheDocument();
  expect(within(comboPoints).queryByRole('table')).not.toBeInTheDocument();
});

it('leaves out the consumable key when none were used and says when there is no data', async () => {
  const fixture = breakdownFixture();
  const { rerender } = render(ResourcePanel, {
    resources: [{ ...fixture.resources[0], max: 0 }],
    consumables: [],
    duration: 120
  });
  expect(screen.queryByText(/Dashed/)).not.toBeInTheDocument();
  expect(FakeChart.created[0].config.options?.scales?.y).toMatchObject({ max: undefined });

  await rerender({ resources: [], consumables: [], duration: 120 });
  expect(screen.getByText('This log has no resource readings for the player.')).toBeInTheDocument();
});

it('explains mana from Spiritual Attunement', () => {
  const [mana] = breakdownFixture().resources;
  render(ResourcePanel, {
    resources: [
      {
        ...mana,
        gainsBySource: [
          { ability: 'Spiritual Attunement', spellId: 31786, count: 4, total: 400, wasted: 0 }
        ]
      }
    ],
    consumables: [],
    duration: 120
  });
  expect(screen.getByText(/returns mana when the player is healed/)).toBeInTheDocument();
});
