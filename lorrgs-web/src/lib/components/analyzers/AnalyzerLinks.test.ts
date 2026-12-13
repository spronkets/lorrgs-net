import { render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import AnalyzerLinks from './AnalyzerLinks.svelte';

it('shows an icon link per analyzer that reads the edition', () => {
  render(AnalyzerLinks, {
    fight: { reportCode: 'AbC12', fightId: 4, sourceId: 2 },
    edition: 'retail'
  });
  const nav = screen.getByRole('navigation', { name: 'Open this fight on' });
  const links = screen.getAllByRole('link');
  expect(links.map((link) => link.textContent?.trim())).toEqual([
    'Warcraft Logs',
    'lorrgs.io',
    'WoWAnalyzer',
    'Wipefest'
  ]);
  expect(screen.getByRole('link', { name: 'Wipefest' })).toHaveAttribute('target', '_blank');
  expect(screen.getByRole('link', { name: 'Wipefest' })).toHaveAttribute(
    'rel',
    'noopener noreferrer'
  );
  expect(nav.querySelectorAll('svg')).toHaveLength(4);
});

it('shows nothing without a report', () => {
  render(AnalyzerLinks, {
    fight: { reportCode: '', fightId: null, sourceId: null },
    edition: 'retail'
  });
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument();
});
