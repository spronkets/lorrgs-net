import { render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import { modernTree, tabTree } from '../../testing/talentFixture';
import TalentTreeGraph from './TalentTreeGraph.svelte';

const states = (container: HTMLElement) =>
  [...container.querySelectorAll('.talent')].map((talent) =>
    ['maxed', 'partial', 'untaken'].find((state) => talent.classList.contains(state))
  );

it('draws each talent with its icon, shape and rank, lighting taken ones and their links', () => {
  const { container } = render(TalentTreeGraph, {
    tree: modernTree,
    talents: { 11: 1, 22: 1, 41: 1, 61: 1 }
  });
  // class (square, choice), the two hero trees, spec
  expect(states(container)).toEqual(['maxed', 'maxed', 'untaken', 'maxed', 'partial']);
  expect(container.querySelector('.talent.choice')).not.toBeNull();
  expect(container.querySelectorAll('.talent.circle')).toHaveLength(3);
  // the choice taken shows its own icon only
  const choice = screen.getByRole('img', { name: 'Right Choice: 1/1' });
  expect([...choice.querySelectorAll('img')].map((img) => img.getAttribute('src'))).toEqual([
    'https://wow.zamimg.com/images/wow/icons/medium/icon_22.jpg'
  ]);
  expect(screen.getByRole('img', { name: 'Two Ranks: 1/2' })).toHaveTextContent('1/2');
  // the card leaves untaken talents without a rank
  expect(
    screen.getByRole('img', { name: 'Sentinel Talent: 0/1' }).querySelector('.rank')
  ).toBeNull();
  // Sentinel isn't the chosen hero tree
  expect(screen.getByText('Sentinel')).toHaveClass('other-hero');
  expect(screen.getByText('Pack Leader')).not.toHaveClass('other-hero');
  const links = container.querySelectorAll('line.link');
  expect(links).toHaveLength(1);
  expect(links[0]).toHaveClass('taken');
  expect(container.querySelector('marker')).toBeNull();
  expect(container.querySelector('a')).toBeNull();
});

it('splits an untaken choice and links talents to Wowhead in the edition', () => {
  render(TalentTreeGraph, { tree: modernTree, talents: {}, size: 'detail', edition: 'retail' });
  const choice = screen.getByRole('link', { name: 'Left Choice / Right Choice: 0/1' });
  expect(choice.querySelectorAll('img')).toHaveLength(2);
  expect(choice).toHaveAttribute('href', 'https://www.wowhead.com/spell=210');
  expect(choice.querySelector('.rank')).toHaveTextContent('0');
});

it('draws three-tab trees with points per tab, dividers and arrows', () => {
  const { container } = render(TalentTreeGraph, {
    tree: tabTree,
    talents: { 1011: 3, 1021: 1 },
    size: 'detail',
    edition: 'forever'
  });
  expect(container.querySelectorAll('line.divider')).toHaveLength(2);
  expect(
    [...container.querySelectorAll('.heading')].map((label) => label.textContent?.trim())
  ).toEqual(['Arcane (4)', 'Fire (0)', 'Frost (0)']);
  expect(container.querySelectorAll('.talent.square')).toHaveLength(4);
  const arcane = screen.getByRole('link', { name: 'Arcane One: 3/5' });
  expect(arcane).toHaveClass('partial');
  expect(arcane).toHaveAttribute('href', 'https://www.wowhead.com/forever/spell=10110');
  expect(container.querySelector('line.link')?.getAttribute('marker-end')).toMatch(
    /arrow-taken\)$/
  );
});
