import { formatAmount } from './breakdownUtils';
import type { RaidAuditRow, RaidDeath, RaidMechanics } from './models/PlayerBreakdown';

/** The second after which events are ignored: the raid's nth death, or never when n is 0. */
export function deathCutoff(mechanics: RaidMechanics, deathLimit: number): number {
  const death = deathLimit > 0 ? mechanics.deaths[deathLimit - 1] : undefined;
  return death ? death.seconds : Number.POSITIVE_INFINITY;
}

export type RaidEventCategory = 'death' | 'avoidable' | 'soak' | 'potion' | 'healthstone';

export const RAID_EVENT_CATEGORIES: { id: RaidEventCategory; label: string }[] = [
  { id: 'death', label: 'Deaths' },
  { id: 'avoidable', label: 'Avoidable damage' },
  { id: 'soak', label: 'Soaks' },
  { id: 'potion', label: 'Potions and runes' },
  { id: 'healthstone', label: 'Healthstones' }
];

export interface RaidEvent {
  seconds: number;
  player: string;
  className: string | null;
  category: RaidEventCategory;
  text: string;
}

/** Every death, rule hit and consumable use up to the cutoff, in time order. */
export function raidEvents(
  mechanics: RaidMechanics,
  cutoff = Number.POSITIVE_INFINITY
): RaidEvent[] {
  const events: RaidEvent[] = [];
  for (const death of mechanics.deaths) {
    events.push({
      ...death,
      category: 'death',
      text: `died${death.killingAbility ? ` to ${death.killingAbility}` : ''}`
    });
  }
  for (const rule of mechanics.rules) {
    const soak = rule.kind === 'soak';
    for (const hit of rule.hits) {
      events.push({
        seconds: hit.seconds,
        player: hit.player,
        className: hit.className,
        category: soak ? 'soak' : 'avoidable',
        text: `${soak ? 'soaked' : 'hit by'} ${rule.ability} (${formatAmount(hit.amount)})`
      });
    }
  }
  for (const use of mechanics.consumables) {
    events.push({
      seconds: use.seconds,
      player: use.player,
      className: use.className,
      category: use.kind === 'Healthstone' ? 'healthstone' : 'potion',
      text: `used ${use.ability}`
    });
  }
  return events
    .filter((event) => event.seconds <= cutoff)
    .sort((a, b) => a.seconds - b.seconds || a.player.localeCompare(b.player));
}

export interface PreparationCheck {
  label: string;
  ok: boolean;
}

export interface PlayerReview {
  player: string;
  className: string | null;
  tank: boolean;
  deaths: RaidDeath[];
  avoidableHits: number;
  avoidableDamage: number;
  soaks: number;
  potions: number;
  healthstones: number;
  checks: PreparationCheck[];
  /** Share of preparation checks passed, 0–100; null without pull information. */
  preparation: number | null;
  /** 100, less 30 per death and 5 per avoidable hit. */
  mechanics: number;
  /** The mean of the mechanics and preparation scores (mechanics alone without pull information). */
  score: number;
}

/** What a player's pull information says about their preparation; checks an edition lacks are left out. */
export function preparationChecks(row: RaidAuditRow): PreparationCheck[] {
  const checks: PreparationCheck[] = [
    {
      label: row.missingEnchantSlots.length
        ? `Enchants missing: ${row.missingEnchantSlots.join(', ')}`
        : 'Enchants',
      ok: !row.missingEnchantSlots.length
    }
  ];
  if (row.missingWeaponEnhancements != null) {
    checks.push({
      label: row.missingWeaponEnhancements.length
        ? `Oil or stone missing: ${row.missingWeaponEnhancements.join(', ')}`
        : 'Oil or stone',
      ok: !row.missingWeaponEnhancements.length
    });
  }
  if (row.emptySocketSlots != null) {
    checks.push({
      label: row.emptySocketSlots.length
        ? `Empty sockets: ${row.emptySocketSlots.join(', ')}`
        : 'Gems',
      ok: !row.emptySocketSlots.length
    });
  }
  const flask = row.flasks.length > 0 || row.elixirs.length > 0;
  checks.push({ label: flask ? 'Flask or elixirs' : 'No flask or elixirs', ok: flask });
  checks.push({ label: row.food.length ? 'Food' : 'No food buff', ok: row.food.length > 0 });
  return checks;
}

/** A review per player: mechanics, consumables and preparation, lowest score first. */
export function playerReviews(
  mechanics: RaidMechanics,
  rows: RaidAuditRow[],
  cutoff = Number.POSITIVE_INFINITY
): PlayerReview[] {
  const reviews = new Map<string, PlayerReview>();
  const review = (player: string, className: string | null): PlayerReview => {
    let entry = reviews.get(player);
    if (!entry) {
      entry = {
        player,
        className,
        tank: mechanics.tanks.includes(player),
        deaths: [],
        avoidableHits: 0,
        avoidableDamage: 0,
        soaks: 0,
        potions: 0,
        healthstones: 0,
        checks: [],
        preparation: null,
        mechanics: 100,
        score: 100
      };
      reviews.set(player, entry);
    }
    entry.className ??= className;
    return entry;
  };
  for (const row of rows) {
    const entry = review(row.name, row.className);
    entry.checks = preparationChecks(row);
  }
  const within = <T extends { seconds: number }>(items: T[]) =>
    items.filter((item) => item.seconds <= cutoff);
  for (const death of within(mechanics.deaths))
    review(death.player, death.className).deaths.push(death);
  for (const rule of mechanics.rules) {
    for (const hit of within(rule.hits)) {
      const entry = review(hit.player, hit.className);
      if (rule.kind === 'soak') entry.soaks++;
      else {
        entry.avoidableHits++;
        entry.avoidableDamage += hit.amount;
      }
    }
  }
  for (const use of within(mechanics.consumables)) {
    const entry = review(use.player, use.className);
    if (use.kind === 'Healthstone') entry.healthstones++;
    else entry.potions++;
  }
  for (const entry of reviews.values()) {
    entry.mechanics = Math.max(0, 100 - 30 * entry.deaths.length - 5 * entry.avoidableHits);
    entry.preparation = entry.checks.length
      ? Math.round((100 * entry.checks.filter((check) => check.ok).length) / entry.checks.length)
      : null;
    entry.score =
      entry.preparation === null
        ? entry.mechanics
        : Math.round((entry.mechanics + entry.preparation) / 2);
  }
  return [...reviews.values()].sort(
    (a, b) => a.score - b.score || a.player.localeCompare(b.player)
  );
}
