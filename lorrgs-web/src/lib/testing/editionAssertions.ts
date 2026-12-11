import { expect } from 'vitest';
import type { RaidEdition } from '../models/RaidEdition';

/**
 * Asserts `container` has exactly one shared edition selector, that it lists `expectedOrder`, shows each
 * edition's catalog icon, and marks only `selected` as active.
 */
export function expectEditionSelector(
  container: HTMLElement,
  editions: RaidEdition[],
  expectedOrder: string[],
  selected: string
) {
  // Every page uses the one shared EditionSelector: a single labelled section with its heading.
  const sections = container.querySelectorAll(
    'section.edition-selection[aria-label="Edition selection"]'
  );
  expect(sections, 'exactly one shared edition selector').toHaveLength(1);
  expect(sections[0].querySelector('h3.edition-label')?.textContent?.trim()).toBe('Edition');
  const strip = sections[0].querySelector('.icon-strip');
  expect(strip, 'edition selector is rendered').not.toBeNull();
  const buttons = Array.from(strip!.querySelectorAll('button'));

  expect(buttons.map((button) => button.getAttribute('title'))).toEqual(expectedOrder);
  for (const button of buttons) {
    const name = button.getAttribute('title');
    const edition = editions.find((item) => item.name === name);
    expect(edition, `catalog edition for ${name}`).toBeDefined();
    const icons = Array.from(button.querySelectorAll('img')).map((img) => img.getAttribute('src'));
    expect(icons.length, `${name} icon`).toBeGreaterThan(0);
    expect(icons.every((src) => src === `/images/wow/editions/${edition!.icon}`)).toBe(true);
    expect(button.classList.contains('active'), `${name} active state`).toBe(name === selected);
  }
}
