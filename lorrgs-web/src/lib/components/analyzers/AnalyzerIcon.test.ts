import { render } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import AnalyzerIcon from './AnalyzerIcon.svelte';

it.each(['warcraftlogs', 'lorrgs', 'wowanalyzer', 'wipefest', 'parseforge'] as const)(
  'draws a decorative %s icon at the given size',
  (site) => {
    const { container } = render(AnalyzerIcon, { site, size: 24 });
    const svg = container.querySelector('svg')!;
    expect(svg).toHaveAttribute('aria-hidden', 'true');
    expect(svg).toHaveAttribute('width', '24');
    expect(svg.querySelectorAll('path').length).toBeGreaterThan(0);
  }
);

it('gives each gradient its own id', () => {
  const { container } = render(AnalyzerIcon, { site: 'wipefest' });
  const id = container.querySelector('linearGradient')!.id;
  expect(container.querySelector('circle')).toHaveAttribute('fill', `url(#${id})`);
  expect(container.querySelector('svg')).toHaveAttribute('width', '18');
});
