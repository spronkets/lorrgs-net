import type { CooldownUsage, GearItem, PlayerBreakdown } from './models/PlayerBreakdown';

/** Seconds as m:ss. */
export function formatClock(seconds: number): string {
  const whole = Math.max(0, Math.round(Number.isFinite(seconds) ? seconds : 0));
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

/** Large numbers shortened: 1,234 · 12.3k · 1.23M. */
export function formatAmount(value: number): string {
  const amount = Number.isFinite(value) ? value : 0;
  if (Math.abs(amount) >= 1_000_000) return `${(amount / 1_000_000).toFixed(2)}M`;
  if (Math.abs(amount) >= 10_000) return `${(amount / 1000).toFixed(1)}k`;
  return Math.round(amount).toLocaleString('en-US');
}

/**
 * The API edition slug of the game a log was recorded in, from the expansion its combatant info gives
 * (e.g. "forever"); the selected edition only when the log doesn't say. A Forever log keeps Forever's
 * talents and Wowhead links whatever edition is selected.
 */
export function logEdition(expansion: string | null | undefined, fallback: string): string {
  switch ((expansion ?? '').toLowerCase().replace(/[^a-z]/g, '')) {
    case 'forever':
      return 'forever';
    case 'retail':
    case 'midnight':
    case 'thewarwithin':
    case 'dragonflight':
      return 'retail';
    case 'mop':
    case 'mists':
    case 'mistsofpandaria':
    case 'classicmop':
      return 'mop';
    case 'anniversary':
    case 'tbc':
    case 'burningcrusade':
      return 'anniversary';
    case 'sod':
    case 'classicsod':
      return 'classic_sod';
    case 'era':
    case 'classic':
    case 'classicera':
    case 'vanilla':
      return 'era';
    default:
      return fallback;
  }
}

/** Wowhead's site section for each edition's API slug; editions without their own use Classic. */
const WOWHEAD_SECTIONS: Record<string, string> = {
  retail: '',
  era: 'classic/',
  classic_sod: 'classic/',
  // WoW Forever's new items are only in Wowhead's Forever section.
  forever: 'forever/',
  anniversary: 'tbc/',
  mop: 'mop-classic/'
};

export function wowheadBase(edition: string): string {
  return `https://www.wowhead.com/${WOWHEAD_SECTIONS[edition?.toLowerCase()] ?? 'classic/'}`;
}

/** An item link whose Wowhead tooltip shows the enchant and gems the player had. */
export function wowheadItemUrl(edition: string, item: GearItem): string {
  const params = new URLSearchParams();
  if (item.permanentEnchant) params.set('ench', String(item.permanentEnchant));
  const gems = item.gems.map((gem) => gem.id).filter((id) => id > 0);
  if (gems.length) params.set('gems', gems.join(':'));
  const query = params.toString();
  return `${wowheadBase(edition)}item=${item.itemId}${query ? `?${query}` : ''}`;
}

export function wowheadSpellUrl(edition: string, spellId: number): string {
  return `${wowheadBase(edition)}spell=${spellId}`;
}

/** Position of a time as a percentage of the fight, clamped to the track. */
export function fightPercent(seconds: number, duration: number): number {
  if (!(duration > 0)) return 0;
  return Math.min(100, Math.max(0, (seconds / duration) * 100));
}

export const ITEM_QUALITY_NAMES = [
  'poor',
  'common',
  'uncommon',
  'rare',
  'epic',
  'legendary',
  'artifact',
  'heirloom'
];

export function itemQualityName(quality: number): string {
  return ITEM_QUALITY_NAMES[quality] ?? 'common';
}

export interface BreakdownCheck {
  tone: 'warn' | 'info';
  text: string;
}

/** Things worth a look, each stated as a fact from the log rather than a grade. */
/** "Cooldown · 2 uses of 3 possible · 5:00 cooldown · shortest gap 1:10"; counts only from game-data cooldowns. */
export function cooldownDetail(cooldown: CooldownUsage): string {
  const uses = cooldown.useSeconds.length;
  let text = `${cooldown.category} · ${uses} ${uses === 1 ? 'use' : 'uses'}`;
  if (cooldown.possibleUses) {
    text += ` of ${cooldown.possibleUses} possible`;
  }
  if (cooldown.cooldownSeconds) {
    text += ` · ${formatClock(cooldown.cooldownSeconds)} cooldown`;
  }
  if (cooldown.shortestGapSeconds)
    text += ` · shortest gap ${formatClock(cooldown.shortestGapSeconds)}`;
  return text;
}

export function breakdownChecks(breakdown: PlayerBreakdown): BreakdownCheck[] {
  const checks: BreakdownCheck[] = [];
  const missingEnchants = breakdown.character?.missingEnchantSlots ?? [];
  if (missingEnchants.length) {
    checks.push({ tone: 'warn', text: `Missing enchant: ${missingEnchants.join(', ')}` });
  }
  for (const missing of breakdown.consumables.missing) {
    checks.push({ tone: 'warn', text: `No ${missing.toLowerCase()} at the pull` });
  }
  const { potionsUsed, potionsPossible } = breakdown.consumables;
  if (potionsPossible !== null && potionsUsed < potionsPossible) {
    checks.push({ tone: 'warn', text: `Potions: ${potionsUsed} of ${potionsPossible} possible` });
  }
  for (const cooldown of breakdown.cooldowns) {
    const possible = cooldown.possibleUses;
    if (possible && possible > cooldown.useSeconds.length) {
      checks.push({
        tone: 'warn',
        text: `${cooldown.ability}: ${cooldown.useSeconds.length} of ${possible} possible uses`
      });
    }
  }
  for (const resource of breakdown.resources) {
    if (resource.wasted > 0) {
      checks.push({
        tone: 'info',
        text: `${formatAmount(resource.wasted)} ${resource.name.toLowerCase()} wasted by overcapping`
      });
    }
    if (resource.type === 0 && resource.max > 0) {
      const percent = Math.round((resource.ending / resource.max) * 100);
      checks.push({ tone: 'info', text: `Ended the fight with ${percent}% mana` });
    }
  }
  if (breakdown.activity.casts > 0 && breakdown.activity.activeTimePercent < 85) {
    checks.push({
      tone: 'info',
      text: `Casting about ${Math.round(breakdown.activity.activeTimePercent)}% of the fight (estimate)`
    });
  }
  return checks;
}
