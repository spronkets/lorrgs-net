import { render, screen, within } from '@testing-library/svelte';
import { expect, it, vi } from 'vitest';
import { loadTalentTree } from '../../talents/talentTrees';
import { modernTree } from '../../testing/talentFixture';

vi.mock('../../talents/talentTrees', () => ({ loadTalentTree: vi.fn() }));
import CharacterPanel from './CharacterPanel.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

const row = (slot: string) => screen.getByRole('rowheader', { name: slot }).closest('tr')!;

it('lists gear with item level, enchant state and gems, linking each item to Wowhead', () => {
  render(CharacterPanel, { character: breakdownFixture().character, edition: 'forever' });

  expect(screen.getByRole('heading', { name: 'Gear · item level 61.2' })).toBeInTheDocument();
  expect(row('Head')).toHaveTextContent('Enchanted');
  expect(row('Shoulder')).toHaveClass('missing');
  expect(row('Shoulder')).toHaveTextContent('Missing');
  expect(row('Main hand')).toHaveTextContent('Crusader + Brilliant Mana Oil');
  expect(within(row('Main hand')).getAllByRole('cell').at(-1)).toHaveTextContent('1');
  expect(within(row('Neck')).getAllByRole('cell')[2]).toHaveTextContent('–');
  const link = within(row('Main hand')).getByRole('link', { name: 'Ironfoe' });
  expect(link).toHaveAttribute(
    'href',
    'https://www.wowhead.com/forever/item=279910?ench=1900&gems=5'
  );
  expect(link).toHaveClass('quality-uncommon');
  expect(within(row('Head')).getByRole('link')).toHaveClass('quality-epic');
  expect(within(row('Neck')).getByRole('link')).toHaveClass('quality-legendary');
});

it('falls back to ids when names could not be looked up', () => {
  const character = breakdownFixture().character!;
  const mainHand = character.gear.find((item) => item.slotName === 'Main hand')!;
  render(CharacterPanel, {
    character: {
      ...character,
      gear: [{ ...mainHand, name: null, permanentEnchantName: null, temporaryEnchantName: null }]
    },
    edition: 'forever'
  });

  expect(row('Main hand')).toHaveTextContent('Enchanted + temporary');
  expect(within(row('Main hand')).getByRole('link', { name: 'Item 279910' })).toBeInTheDocument();
});

it('marks empty gem sockets where the sockets are known', () => {
  const character = breakdownFixture().character!;
  const [first, second, third] = character.gear;
  render(CharacterPanel, {
    character: {
      ...character,
      gear: [
        { ...first!, sockets: 2, emptySockets: 1 },
        { ...second!, sockets: 0, emptySockets: 0 },
        { ...third!, sockets: 1, emptySockets: 0, gems: [{ id: 5, itemLevel: 1, icon: null }] }
      ],
      emptySocketSlots: [first!.slotName]
    },
    edition: 'anniversary'
  });

  const gems = (slot: string) => within(row(slot)).getAllByRole('cell').at(-1);
  expect(gems(first!.slotName)).toHaveTextContent(/of 2 · 1 empty/);
  expect(gems(first!.slotName)).toHaveClass('gap');
  expect(row(first!.slotName)).toHaveClass('missing');
  expect(gems(second!.slotName)).toHaveTextContent('–');
  expect(gems(third!.slotName)).toHaveTextContent('1 of 1');
  expect(screen.getByText(`Empty gem sockets: ${first!.slotName}.`)).toBeInTheDocument();
});

it('shows stats, talents and raid buffs at the pull', () => {
  render(CharacterPanel, { character: breakdownFixture().character, edition: 'retail' });

  const stats = screen.getByRole('region', { name: 'Stats' });
  expect(within(stats).getByText('Agility').nextElementSibling).toHaveTextContent('541');
  expect(screen.getByRole('link', { name: 'Lone Wolf' })).toHaveAttribute(
    'href',
    'https://www.wowhead.com/spell=415370'
  );
  expect(
    within(screen.getByRole('region', { name: 'Raid buffs at the pull' })).getByText('Battle Shout')
  ).toBeInTheDocument();
});

it('leaves out empty sections and explains a log without character data', async () => {
  const character = { ...breakdownFixture().character!, stats: [], talents: [], raidBuffs: [] };
  const { rerender } = render(CharacterPanel, { character, edition: 'retail' });
  expect(screen.queryByRole('region', { name: 'Stats' })).not.toBeInTheDocument();
  expect(screen.queryByRole('region', { name: 'Talents and passives' })).not.toBeInTheDocument();

  await rerender({ character: null, edition: 'retail' });
  expect(screen.getByText('This log has no gear or stats for the player.')).toBeInTheDocument();
});

it('shows the talent tree when the log has talent choices', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(modernTree);
  // The log's own spec id (Warcraft Logs') isn't the tree's: the tree comes from the talents' spec.
  const character = {
    ...breakdownFixture().character!,
    specId: 1485,
    talentSpecId: 254,
    talentTree: { 11: 1 }
  };
  render(CharacterPanel, { character, edition: 'retail' });
  expect(await screen.findByRole('textbox', { name: 'Talent import string' })).toBeInTheDocument();
  expect(loadTalentTree).toHaveBeenCalledWith('retail', 254);
});

it('shows no tree when the talents match none of the edition trees', () => {
  const character = {
    ...breakdownFixture().character!,
    specId: 1485,
    talentSpecId: null,
    talentTree: { 11: 1 }
  };
  render(CharacterPanel, { character, edition: 'forever' });
  expect(loadTalentTree).not.toHaveBeenCalled();
});

it('shows the race and faction, and each racial trait with what it does and its uses', () => {
  const character = breakdownFixture().character!;
  render(CharacterPanel, {
    character: {
      ...character,
      race: 'Orc',
      raceAbility: 'Blood Fury',
      faction: 'Horde',
      factionSource: 'racial',
      racialTraits: [
        {
          spellId: 20572,
          name: 'Blood Fury',
          icon: 'racial_orc_berserkerstrength',
          description: 'Increases Attack Power and Spell Power by 10% for 15 sec.',
          cooldown: '2 min cooldown',
          casts: 2
        },
        {
          spellId: 20573,
          name: 'Hardiness',
          icon: null,
          description: 'Duration of Stun effects on you reduced by 20%.',
          cooldown: null,
          casts: 0
        }
      ]
    },
    edition: 'forever'
  });
  const identity = screen.getByRole('region', { name: 'Race and faction' });
  expect(identity).not.toHaveTextContent('(');
  expect(within(identity).getByText('Orc')).toBeInTheDocument();
  expect(within(identity).getByText('Horde')).toHaveClass('faction-name', 'horde');
  const traits = within(identity).getAllByRole('listitem');
  expect(traits).toHaveLength(2);
  expect(within(traits[0]).getByRole('link', { name: 'Blood Fury' })).toHaveAttribute(
    'href',
    'https://www.wowhead.com/forever/spell=20572'
  );
  expect(traits[0]).toHaveTextContent('2 min cooldown');
  expect(traits[0]).toHaveTextContent('Used 2 times');
  expect(traits[0]).toHaveTextContent('Increases Attack Power and Spell Power by 10% for 15 sec.');
  expect(traits[0].querySelector('img')).toHaveAttribute(
    'src',
    'https://wow.zamimg.com/images/wow/icons/medium/racial_orc_berserkerstrength.jpg'
  );
  expect(traits[1]).not.toHaveTextContent('Used');
  expect(traits[1].querySelector('img')).toBeNull();
});

it('says when the log shows no race and leaves an unknown faction unknown', () => {
  render(CharacterPanel, {
    character: { ...breakdownFixture().character!, race: null, faction: null, racialTraits: [] },
    edition: 'forever'
  });
  const identity = screen.getByRole('region', { name: 'Race and faction' });
  expect(identity).toHaveTextContent('Not in this log');
  expect(identity).toHaveTextContent('Unknown');
  expect(within(identity).queryByRole('list')).not.toBeInTheDocument();
});

it('shows an Alliance faction from the guild', () => {
  render(CharacterPanel, {
    character: { ...breakdownFixture().character!, faction: 'Alliance', factionSource: 'guild' },
    edition: 'forever'
  });
  expect(
    within(screen.getByRole('region', { name: 'Race and faction' })).getByText('Alliance')
  ).toHaveClass('alliance');
});
