import { expect } from 'vitest';
import type { RaidEdition } from '../models/RaidEdition';

/**
 * Asserts the edition card selector inside `container` lists `expectedOrder`, shows each
 * edition's catalog icon, and marks only `selected` as active.
 */
export function expectEditionSelector(
  container: HTMLElement,
  editions: RaidEdition[],
  expectedOrder: string[],
  selected: string
) {
  const strip = container.querySelector('.icon-strip[aria-label="Edition selection"]');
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
