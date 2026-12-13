/** A spell from the game data ported from lorrgs. Cooldown and duration are seconds. */
export interface GameSpell {
  id: number;
  name: string;
  icon: string;
  cooldown: number;
  duration: number;
  color: string;
  show: boolean;
  variations: number[];
  tags: string[];
  event: string;
  roles: string[];
}

export interface GameSpec {
  id: number | null;
  name: string;
  role: string;
  spells: GameSpell[];
}

export interface GameClass {
  id: number;
  name: string;
  color: string;
  spells: GameSpell[];
  specs: GameSpec[];
}

export interface GamePotion {
  id: number;
  name: string;
  icon: string;
  item: number | null;
  cooldown: number;
  duration: number;
  variations: number[];
  roles: string[];
}

/** Spells with cooldowns per class and spec, racials, externals and consumables of one game version. */
export interface GameCatalog {
  version: string;
  source: string;
  classes: GameClass[];
  racials: GameSpell[];
  externals: GameSpell[];
  potions: GamePotion[];
  foods: { id: number; name: string }[];
  flasks: { id: number; name: string; kind: string }[];
}
