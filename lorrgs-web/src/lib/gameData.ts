import { get } from './common/http/apiClient';
import type { GameCatalog } from './models/GameCatalog';

const catalogs = new Map<string, Promise<GameCatalog | null>>();

/** The edition's game data, fetched once and shared; null when the edition has none (or it failed to load). */
export function loadGameCatalog(edition: string): Promise<GameCatalog | null> {
  const key = edition.trim().toLowerCase();
  if (!key) return Promise.resolve(null);
  let pending = catalogs.get(key);
  if (!pending) {
    pending = get<GameCatalog>(
      `/worlddata/game-data?${new URLSearchParams({ edition: key })}`
    ).catch(() => null);
    catalogs.set(key, pending);
  }
  return pending;
}

/** Forgets loaded catalogs (for tests). */
export function clearGameCatalogs() {
  catalogs.clear();
}

/** Cooldown seconds by spell id, including every variation id, from class, spec, racial, external and potion spells. */
export function cooldownsById(catalog: GameCatalog | null): Map<number, number> {
  const cooldowns = new Map<number, number>();
  if (!catalog) return cooldowns;
  const spells = [
    ...catalog.classes.flatMap((wowClass) => [
      ...wowClass.spells,
      ...wowClass.specs.flatMap((spec) => spec.spells)
    ]),
    ...catalog.racials,
    ...catalog.externals,
    ...catalog.potions
  ];
  for (const spell of spells) {
    if (!(spell.cooldown > 0)) continue;
    for (const id of [spell.id, ...spell.variations])
      if (!cooldowns.has(id)) cooldowns.set(id, spell.cooldown);
  }
  return cooldowns;
}
