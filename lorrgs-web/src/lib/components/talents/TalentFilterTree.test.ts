import { fireEvent, render, screen } from '@testing-library/svelte';
import { expect, it, vi } from 'vitest';
import { modernTree, tabTree } from '../../testing/talentFixture';
import TalentFilterTree from './TalentFilterTree.svelte';

const shares: Record<number, number> = { 11: 1, 21: 0.4, 22: 0.6, 31: 0.5, 41: 0.5, 61: 0 };

function setup(filter = {}) {
  const onpick = vi.fn();
  const onclear = vi.fn();
  const result = render(TalentFilterTree, {
    tree: modernTree,
    filter,
    share: (id: number) => shares[id] ?? 0,
    onpick,
    onclear
  });
  return { ...result, onpick, onclear };
}

it('gives every talent a button naming it, its share and its filter state', () => {
  const { container } = setup({ 21: 'with', 31: 'without' });
  expect(
    screen.getByRole('button', {
      name: 'Left Choice: 40% of players, showing only players with it'
    })
  ).toHaveAttribute('aria-pressed', 'true');
  expect(
    screen.getByRole('button', {
      name: 'Sentinel Talent: 50% of players, showing only players without it'
    })
  ).toBeInTheDocument();
  expect(container.querySelector('.node.with')).not.toBeNull();
  expect(container.querySelector('.node.without')).not.toBeNull();
  // everyone or no one: nothing to filter by
  expect(container.querySelectorAll('.node.fixed')).toHaveLength(2);
  expect(container.querySelectorAll('.hit-left, .hit-right')).toHaveLength(2);
  expect(container.querySelectorAll('.hit-square')).toHaveLength(1);
  expect(container.querySelectorAll('clipPath[id^="talent-clip-"]')).toHaveLength(3);
  expect([...container.querySelectorAll('.label')].map((label) => label.textContent)).toEqual([
    'Hunter',
    'Sentinel',
    'Pack Leader',
    'Marksmanship'
  ]);
});

it('picks on click, clears on right click and ignores talents with nothing to filter', async () => {
  const { onpick, onclear } = setup();
  await fireEvent.click(screen.getByRole('button', { name: /^Right Choice/ }));
  expect(onpick).toHaveBeenCalledWith(22);
  await fireEvent.contextMenu(screen.getByRole('button', { name: /^Right Choice/ }));
  expect(onclear).toHaveBeenCalledWith(22);
  await fireEvent.click(screen.getByRole('button', { name: /^Active Shot/ }));
  expect(onpick).toHaveBeenCalledTimes(1);
  expect(screen.getByRole('button', { name: /^Active Shot/ })).toHaveAttribute(
    'aria-disabled',
    'true'
  );
});

it('shows the talent and how many players take it on hover or focus', async () => {
  setup();
  const button = screen.getByRole('button', { name: /^Left Choice/ });
  await fireEvent.pointerEnter(button);
  const tooltip = screen.getByRole('tooltip');
  expect(tooltip).toHaveTextContent('Left Choice');
  expect(tooltip).toHaveTextContent('40% of players');
  expect(tooltip).toHaveTextContent('Passive');
  await fireEvent.pointerLeave(button);
  expect(screen.queryByRole('tooltip')).not.toBeInTheDocument();
  await fireEvent.focus(screen.getByRole('button', { name: /^Active Shot/ }));
  expect(screen.getByRole('tooltip')).not.toHaveTextContent('Passive');
  await fireEvent.blur(screen.getByRole('button', { name: /^Active Shot/ }));
  expect(screen.queryByRole('tooltip')).not.toBeInTheDocument();
});

it('draws three-tab trees with dividers and square talents', () => {
  const { container } = render(TalentFilterTree, {
    tree: {
      ...tabTree,
      nodes: tabTree.nodes.map((node) => ({
        ...node,
        entries: node.entries.map((entry) => ({ ...entry, icon: '' }))
      }))
    },
    filter: {},
    share: () => 0.5,
    onpick: vi.fn(),
    onclear: vi.fn()
  });
  expect(container.querySelectorAll('line.divider')).toHaveLength(2);
  expect(container.querySelectorAll('image')).toHaveLength(0);
  expect(container.querySelectorAll('.hit-square')).toHaveLength(4);
});
