// Ports the game data of the original lorrgs app (https://github.com/gitarrg/lorrgs, MIT) into one JSON
// catalog per game version: classes and specs with their spells (cooldown, duration, variations), racials,
// externals and potions. Foods, flasks, elixirs and augment runes are not in lorrgs; they come from
// scripts/consumables.json.
//
// Usage: node scripts/port-lorrgs-gamedata.mjs <path to a lorrgs checkout>
// Writes Lorrgs.WarcraftLogs/GameData/{retail,mists,forever}.json.
//
// It reads the Python data files as text: assignments of WowClass/WowSpec/WowSpell/WowPotion, the
// add_spell/add_buff/add_debuff calls, add_variation, and attribute assignments. Loops and process_casts
// overrides are not interpreted; the few loops that attach spells to specs are handled by rule below.

import { execFileSync } from 'node:child_process';
import { readFileSync, readdirSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = process.argv[2];
if (!root || !existsSync(join(root, 'lorgs', 'data'))) {
  console.error('Usage: node scripts/port-lorrgs-gamedata.mjs <path to a lorrgs checkout>');
  process.exit(1);
}
const here = dirname(fileURLToPath(import.meta.url));
const outDir = join(here, '..', 'Lorrgs.WarcraftLogs', 'GameData');
const data = join(root, 'lorgs', 'data');
const commit = execFileSync('git', ['-C', root, 'rev-parse', '--short', 'HEAD']).toString().trim();

const VERSIONS = {
  retail: {
    files: [...pyFiles('retail/classes'), 'retail/racials.py', 'retail/externals.py'],
    consumables: ['expansions/midnight/consumables.py'],
    season: 'retail/seasons/midnight_s2.py'
  },
  mists: { files: pyFiles('mists/classes'), consumables: [], season: null },
  forever: {
    files: [...pyFiles('forever/classes'), 'forever/racials.py', 'forever/externals.py'],
    consumables: ['forever/consumables.py'],
    season: 'forever/seasons/forever.py'
  }
};

const ROLE_CODES = { TANK: 'tank', HEAL: 'heal', MDPS: 'mdps', RDPS: 'rdps', ITEM_ROLE: 'item' };
const TAGS = { DYNAMIC_CD: 'dynamic_cd', RAID_CD: 'raid_cd', DAMAGE: 'dps', DEFENSIVE: 'defensive', TANK: 'tank', MOVE: 'move' };
const EVENTS = { add_spell: 'cast', add_buff: 'applybuff', add_debuff: 'applydebuff', add_event: 'cast' };

function pyFiles(dir) {
  return readdirSync(join(data, dir))
    .filter((name) => name.endsWith('.py') && name !== '__init__.py')
    .map((name) => `${dir}/${name}`);
}

/** Removes comments and docstrings, keeping strings that contain '#' (colours). */
function strip(source) {
  let out = '';
  for (let i = 0; i < source.length; ) {
    if (source.startsWith('"""', i) || source.startsWith("'''", i)) {
      const quote = source.slice(i, i + 3);
      const end = source.indexOf(quote, i + 3);
      i = end < 0 ? source.length : end + 3;
      continue;
    }
    const ch = source[i];
    if (ch === '"' || ch === "'") {
      let j = i + 1;
      while (j < source.length && source[j] !== ch) j += source[j] === '\\' ? 2 : 1;
      out += source.slice(i, j + 1);
      i = j + 1;
      continue;
    }
    if (ch === '#') {
      while (i < source.length && source[i] !== '\n') i++;
      continue;
    }
    out += ch;
    i++;
  }
  return out;
}

/** The text between the parenthesis at `open` and its match. */
function balanced(text, open) {
  let depth = 0;
  for (let i = open; i < text.length; i++) {
    const ch = text[i];
    if (ch === '"' || ch === "'") {
      i = text.indexOf(ch, i + 1);
      continue;
    }
    if (ch === '(' || ch === '[') depth++;
    if (ch === ')' || ch === ']') depth--;
    if (depth === 0) return { body: text.slice(open + 1, i), end: i + 1 };
  }
  throw new Error('Unbalanced call');
}

/** Splits on top-level commas. */
function splitTop(text) {
  const parts = [];
  let depth = 0;
  let start = 0;
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (ch === '"' || ch === "'") {
      i = text.indexOf(ch, i + 1);
      continue;
    }
    if (ch === '(' || ch === '[') depth++;
    if (ch === ')' || ch === ']') depth--;
    if (ch === ',' && depth === 0) {
      parts.push(text.slice(start, i));
      start = i + 1;
    }
  }
  parts.push(text.slice(start));
  return parts.map((part) => part.trim()).filter(Boolean);
}

function makeContext() {
  return { classes: new Map(), specs: new Map(), spells: new Map(), constants: new Map(), specTemplates: new Map() };
}

function value(raw, ctx) {
  raw = raw.trim();
  if (/^-?\d+(\.\d+)?$/.test(raw.replaceAll('_', ''))) return Number(raw.replaceAll('_', ''));
  if (/^(["']).*\1$/s.test(raw)) return raw.slice(1, -1);
  if (raw === 'True') return true;
  if (raw === 'False') return false;
  if (raw === 'None') return null;
  if (raw.startsWith('[')) return splitTop(raw.slice(1, -1)).map((item) => value(item, ctx));
  if (raw.startsWith('SpellTag.')) return TAGS[raw.slice(9)] ?? raw.slice(9).toLowerCase();
  const attribute = raw.match(/^([A-Z_][A-Z0-9_]*)\.(color|name_slug|name)$/);
  if (attribute) {
    const owner = ctx.classes.get(attribute[1]) ?? ctx.specs.get(attribute[1]);
    if (!owner) return undefined;
    return attribute[2] === 'name_slug' ? slug(owner.name) : owner[attribute[2]];
  }
  if (ctx.constants.has(raw)) return ctx.constants.get(raw);
  if (ROLE_CODES[raw]) return ROLE_CODES[raw];
  if (ctx.classes.has(raw) || ctx.specs.has(raw)) return raw; // a reference, resolved by the caller
  return undefined;
}

function kwargs(body, ctx) {
  const result = {};
  const positional = [];
  for (const part of splitTop(body)) {
    const match = part.match(/^([a-z_]+)\s*=\s*([\s\S]+)$/);
    if (match) result[match[1]] = value(match[2], ctx);
    else positional.push(part);
  }
  return { args: result, positional };
}

const slug = (name) => name.toLowerCase().replaceAll("'", '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

function makeSpell(args, eventType) {
  const variations = [...(args.variations ?? []), ...(args.variation ?? [])].filter(Number.isFinite);
  return {
    id: args.spell_id,
    name: args.name ?? '',
    icon: args.icon ?? '',
    cooldown: args.cooldown ?? 0,
    duration: args.duration ?? 0,
    color: args.color ?? '',
    show: args.show ?? true,
    variations,
    tags: (args.tags ?? []).filter(Boolean),
    event: args.event_type ?? eventType
  };
}

function owner(name, ctx) {
  return ctx.specs.get(name) ?? ctx.classes.get(name);
}

function attach(target, spell) {
  if (!target.spells.some((existing) => existing.id === spell.id && existing.event === spell.event)) {
    target.spells.push(spell);
  }
}

function interpret(file, ctx) {
  const text = strip(readFileSync(join(data, file), 'utf8'));
  const versionRoles = file.startsWith('forever') || file.startsWith('mists') || file.startsWith('retail');

  // String constants such as COLOR_INCARNATION = "#..." (used as colours).
  for (const match of text.matchAll(/^([A-Z_][A-Z0-9_]*)\s*=\s*(["'][^"'\n]*["'])\s*$/gm)) {
    ctx.constants.set(match[1], match[2].slice(1, -1));
  }
  // Spec subclasses: class MarksmanshipHunter(WowSpec): with id/index/name/role/wow_class attributes.
  for (const match of text.matchAll(/^class (\w+)\(WowSpec\):([\s\S]*?)(?=^\S)/gm)) {
    const attrs = {};
    for (const attr of match[2].matchAll(/^\s{4}(\w+)\s*(?::\s*[\w[\]| ]+)?=\s*(.+)$/gm)) attrs[attr[1]] = attr[2];
    ctx.specTemplates.set(match[1], attrs);
  }

  const statement = /(?:^|\n)[ \t]*(?:([A-Za-z_][A-Za-z0-9_]*)\s*=\s*)?([A-Za-z_][A-Za-z0-9_]*)(?:\.(add_spell|add_buff|add_debuff|add_event|add_variation))?\(/g;
  for (let match; (match = statement.exec(text)); ) {
    const [, assigned, callee, method] = match;
    const open = match.index + match[0].length - 1;
    const { body, end } = balanced(text, open);
    statement.lastIndex = end;
    const { args, positional } = kwargs(body, ctx);

    if (!method && callee === 'WowClass' && assigned) {
      ctx.classes.set(assigned, { id: args.id, name: args.name, color: args.color ?? '', spells: [], specs: [] });
    } else if (!method && (callee === 'WowSpec' || ctx.specTemplates.has(callee)) && assigned) {
      let specArgs = args;
      if (callee !== 'WowSpec') {
        specArgs = {};
        for (const [key, raw] of Object.entries(ctx.specTemplates.get(callee))) specArgs[key] = value(raw, ctx);
      }
      const wowClass = ctx.classes.get(specArgs.wow_class);
      const spec = { id: specArgs.id ?? null, name: specArgs.name, role: specArgs.role ?? '', className: wowClass?.name ?? '', spells: [] };
      ctx.specs.set(assigned, spec);
      if (wowClass) wowClass.specs.push(spec);
    } else if (!method && callee === 'WowSpell' && assigned) {
      ctx.spells.set(assigned, makeSpell(args, args.event_type ?? 'cast'));
    } else if (method === 'add_variation') {
      ctx.spells.get(callee)?.variations.push(value(positional[0], ctx));
    } else if (method) {
      const target = owner(callee, ctx);
      if (!target) continue;
      let spell;
      if (positional.length && ctx.spells.has(positional[0])) {
        spell = { ...ctx.spells.get(positional[0]), event: EVENTS[method] === 'cast' ? ctx.spells.get(positional[0]).event : EVENTS[method] };
      } else {
        spell = makeSpell(args, EVENTS[method]);
      }
      if (!Number.isFinite(spell.id)) continue;
      attach(target, spell);
      if (assigned) ctx.spells.set(assigned, spell);
    }
  }

  // Attribute assignments after the fact, e.g. BEAR_FORM.color = DRUID.color or spell.show = False.
  for (const match of text.matchAll(/^([A-Z_][A-Z0-9_]*)\.(color|show)\s*=\s*(.+)$/gm)) {
    const spell = ctx.spells.get(match[1]);
    if (spell) spell[match[2]] = value(match[3], ctx);
  }
  if (/for spell in \(?OTHER_(RACIALS|EXTERNALS)\.[\s\S]*?spell\.show = False/.test(text)) {
    for (const spec of ctx.specs.values()) {
      if (spec.className === 'Other') for (const spell of spec.spells) spell.show = false;
    }
  }
  return versionRoles;
}

function potions(files, seasonFile, ctx) {
  const used = seasonFile
    ? [...readFileSync(join(data, seasonFile), 'utf8').matchAll(/consumables=\[([\s\S]*?)\]/g)].flatMap((m) =>
        m[1].split(',').map((name) => name.trim()).filter(Boolean)
      )
    : [];
  const result = [];
  for (const file of files) {
    const text = strip(readFileSync(join(data, file), 'utf8'));
    for (const constant of text.matchAll(/^([A-Z_][A-Z0-9_]*)\s*=\s*(["'][^"'\n]*["'])\s*$/gm)) {
      ctx.constants.set(constant[1], constant[2].slice(1, -1));
    }
    for (const match of text.matchAll(/^([A-Z_][A-Z0-9_]*)\s*=\s*WowPotion\(/gm)) {
      const { body } = balanced(text, match.index + match[0].length - 1);
      const { args } = kwargs(body, ctx);
      if (used.length && !used.includes(match[1])) continue;
      result.push({
        id: args.spell_id,
        name: args.name,
        icon: args.icon ?? '',
        item: args.item ?? null,
        cooldown: args.cooldown ?? 300,
        duration: args.duration ?? 0,
        color: args.color ?? '',
        variations: args.variations ?? [],
        roles: args.roles ?? ['tank', 'heal', 'mdps', 'rdps']
      });
    }
  }
  return result;
}

const extra = JSON.parse(readFileSync(join(here, 'consumables.json'), 'utf8'));
mkdirSync(outDir, { recursive: true });

for (const [version, config] of Object.entries(VERSIONS)) {
  const ctx = makeContext();
  for (const file of config.files) interpret(file, ctx);

  const other = (name) => [...ctx.specs.values()].find((spec) => spec.className === 'Other' && spec.name === name)?.spells ?? [];
  // Externals go to every spec, except those a `for s in HEAL.specs` loop hands to healers only (Innervate).
  const externalsFile = config.files.find((file) => file.endsWith('externals.py'));
  const healerOnly = new Set();
  if (externalsFile) {
    const text = strip(readFileSync(join(data, externalsFile), 'utf8'));
    for (const loop of text.matchAll(/for s in HEAL\.specs:\s*\n\s+s\.add_\w+\(([^)]*)\)/g)) {
      for (const name of loop[1].split(',').map((part) => part.trim())) {
        const spell = ctx.spells.get(name);
        if (spell) healerOnly.add(spell.id);
      }
    }
  }
  const allRoles = ['tank', 'heal', 'mdps', 'rdps'];

  const catalog = {
    version,
    source: `https://github.com/gitarrg/lorrgs/tree/${commit} (MIT)`,
    classes: [...ctx.classes.values()]
      .filter((wowClass) => wowClass.name !== 'Other')
      .map((wowClass) => ({
        id: wowClass.id,
        name: wowClass.name,
        color: wowClass.color,
        spells: wowClass.spells,
        specs: wowClass.specs.map((spec) => ({ id: spec.id, name: spec.name, role: spec.role, spells: spec.spells }))
      })),
    racials: other('Racials'),
    externals: other('Externals').map((spell) => ({ ...spell, roles: healerOnly.has(spell.id) ? ['heal'] : allRoles })),
    potions: potions(config.consumables, config.season, ctx),
    foods: extra[version]?.foods ?? [],
    flasks: extra[version]?.flasks ?? []
  };
  const spellCount =
    catalog.classes.reduce((sum, c) => sum + c.spells.length + c.specs.reduce((s, spec) => s + spec.spells.length, 0), 0);
  writeFileSync(join(outDir, `${version}.json`), JSON.stringify(catalog, null, 2) + '\n');
  console.log(
    `${version}: ${catalog.classes.length} classes, ${spellCount} class/spec spells, ${catalog.racials.length} racials, ` +
      `${catalog.externals.length} externals, ${catalog.potions.length} potions, ${catalog.foods.length} foods, ${catalog.flasks.length} flasks`
  );
}
