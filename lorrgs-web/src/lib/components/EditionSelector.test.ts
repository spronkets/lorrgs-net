import { fireEvent, render, screen } from '@testing-library/svelte';
import { describe, expect, it, vi } from 'vitest';
import EditionSelector from './EditionSelector.svelte';
import { CUSTOM_EDITION_ORDER, CUSTOM_EDITIONS, TEST_EDITIONS } from '../testing/editionFixtures';
import { expectEditionSelector } from '../testing/editionAssertions';

const catalog = { editions: TEST_EDITIONS, instances: {} };
const names = TEST_EDITIONS.map((edition) => edition.name);

describe('EditionSelector', () => {
  it('renders the heading and every catalog edition in catalog order with its icon', () => {
    const { container } = render(EditionSelector, {
      raidCatalog: { editions: CUSTOM_EDITIONS, instances: {} },
      selectedVersion: 'Custom Edition'
    });

    expect(screen.getByRole('region', { name: 'Edition selection' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Edition', level: 3 })).toBeInTheDocument();
    expectEditionSelector(container, CUSTOM_EDITIONS, CUSTOM_EDITION_ORDER, 'Custom Edition');
  });

  it('marks the selected edition and reports a different selection only', async () => {
    const onselect = vi.fn();
    render(EditionSelector, { raidCatalog: catalog, selectedVersion: 'Forever', onselect });

    const forever = screen.getByRole('button', { name: 'Forever' });
    expect(forever).toHaveClass('active');
    expect(forever).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Retail' })).toHaveAttribute('aria-pressed', 'false');

    await fireEvent.click(forever);
    expect(onselect).not.toHaveBeenCalled();
    await fireEvent.click(screen.getByRole('button', { name: 'Retail' }));
    expect(onselect).toHaveBeenCalledExactlyOnceWith('Retail');
  });

  it('shows no editions until the catalog provides them', async () => {
    const { container, rerender } = render(EditionSelector, { raidCatalog: undefined });
    expect(container.querySelectorAll('.edition-selector-button')).toHaveLength(0);

    await rerender({ raidCatalog: catalog });
    expect(container.querySelectorAll('.edition-selector-button')).toHaveLength(names.length);
  });

  it('draws each logo and its outline layer in the same centred box', () => {
    const { container } = render(EditionSelector, {
      raidCatalog: catalog,
      selectedVersion: 'Forever'
    });
    const boxes = [...container.querySelectorAll('.banner-image-stack > .logo-box')];
    expect(boxes).toHaveLength(names.length);
    for (const box of boxes) {
      const images = [...box.querySelectorAll('img.selector-icon')];
      expect(images.map((image) => image.className)).toEqual([
        expect.stringContaining('banner-underlay'),
        expect.stringContaining('banner-base')
      ]);
      expect(images[0].getAttribute('src')).toBe(images[1].getAttribute('src'));
    }
  });
});
