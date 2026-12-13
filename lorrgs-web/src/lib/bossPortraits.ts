const journalBosses = new Set(
  `
lucifron magmadar gehennas garr baron-geddon shazzrah sulfuron-harbinger
golemagg-the-incinerator majordomo-executus ragnaros onyxia razorgore-the-untamed
vaelastrasz-the-corrupt broodlord-lashlayer firemaw ebonroc flamegor chromaggus
nefarian high-priest-venoxis bloodlord-mandokir kurinnaxx general-rajaxx moam
buru-the-gorger ayamiss-the-hunter ossirian-the-unscarred the-prophet-skeram
silithid-royalty battleguard-sartura fankriss-the-unyielding viscidus princess-huhuran
twin-emperors ouro cthun anubrekhan grand-widow-faerlina maexxna noth-the-plaguebringer
heigan-the-unclean loatheb instructor-razuvious gothik-the-harvester patchwerk grobbulus
gluth thaddius sapphiron kelthuzad ghamoo-ra gelihast grubbis viscous-fallout
electrocutioner-6000 akumai mekgineer-thermaplugg crowd-pummeler-9-60 shade-of-eranikus
lorgus-jett avatar-of-hakkar baron-aquanis lady-sarevess attumen-the-huntsman moroes
maiden-of-virtue the-curator terestian-illhoof shade-of-aran netherspite prince-malchezaar
nightbane high-king-maulgar gruul-the-dragonkiller magtheridon hydross-the-unstable
the-lurker-below leotheras-the-blind fathom-lord-karathress morogrim-tidewalker lady-vashj
alar void-reaver high-astromancer-solarian kaelthas-sunstrider rage-winterchill anetheron
kazrogal azgalor archimonde high-warlord-najentus supremus shade-of-akama teron-gorefiend
mother-shahraz reliquary-of-souls illidan-stormrage nalorakk janalai halazzi akilzon
hex-lord-malacrass daakara brutallus kalecgos felmyst eredar-twins muru kiljaeden ulatek
eranog terros magmorax rashok-the-elder assault-of-the-zaqali magmaw argaloth alizabal
occuthar maloriak halfus-wyrmbreaker chimaeron alakir sinestra chogall lord-rhyolith
alysrazor shannox baleroc morchok yorsahj-the-unsleeping ultraxion warlord-zonozz
feng-the-accursed garajal-the-spiritbinder elegon imperial-vizier-zorlok blade-lord-tayak
garalon wind-lord-meljarak amber-shaper-unsok atramedes grand-empress-shekzeer tsulong
lei-shi sha-of-fear horridon ji-kun dark-animus tortos megaera primordius lei-shen ra-den
council-of-elders immerseus norushen iron-qon sha-of-pride galakras iron-juggernaut
general-nazgrim korkron-dark-shaman malkorok siegecrafter-blackfuse garrosh-hellscream
jinrokh-the-breaker thok-the-bloodthirsty the-amalgamation-chamber the-forgotten-experiments
`
    .trim()
    .split(/\s+/)
);

const journalAliases: Record<string, string> = {
  'gurtogg-bloodboil': 'gurtoggbloodboil',
  'the-illidari-council': 'illidari-council',
  'sennarth-the-cold-breath': 'sennarththecoldbreath',
  'dathea-ascended': 'datheaascended',
  'raszageth-the-storm-eater': 'raszageththestorm-eater',
  'warmaster-blackhorn': 'warmasterblackhorn'
};

/**
 * WoW Forever's own bosses have no journal portraits; Wowhead renders each one's model instead
 * (modelviewer/classicplus/webthumbs). Model display ids from Wowhead's Forever NPC pages; encounters without one boss
 * model (Council of Thorns, Time-Lost Battalion) have none.
 */
const foreverBossModels: Record<string, number> = {
  // Barrow Deeps
  'khalith-the-dreadspinner': 144154,
  'elder-tangleclaw': 145087,
  chillhowl: 141938,
  'well-of-sorrow': 144287,
  'ravus-and-darlissa': 105317,
  'dellynar-songwood': 142070,
  amethrax: 144670,
  'sonya-darkhollow': 142071,
  // Hyjal Summit
  'bandalar-summit-guardian': 136071,
  'old-gloomlurker': 140148,
  'gharalis-the-abyssal': 138177,
  'kathris-the-haunted': 136184,
  'anara-chillwind': 136065,
  'elder-minderel': 138023,
  'tracker-stillwind': 136167,
  'ancient-of-decay': 137771,
  'sylvestris-dusksong': 140306,
  'nythus-the-dreambound': 137726,
  'the-wild-king': 139660
};

/** Wowhead's generic boss image: the url for bosses without a portrait. */
export const GENERIC_BOSS_PORTRAIT = 'https://wow.zamimg.com/images/icons/boss.gif';

export function getBossPortraitUrl(slug: string): string {
  const model = foreverBossModels[slug];
  if (model)
    return `https://wow.zamimg.com/modelviewer/classicplus/webthumbs/npc/${model % 256}/${model}.webp`;
  const filename = journalAliases[slug] ?? (journalBosses.has(slug) ? slug : '');
  return filename
    ? `https://wow.zamimg.com/images/wow/journal/ui-ej-boss-${filename}.png`
    : GENERIC_BOSS_PORTRAIT;
}
