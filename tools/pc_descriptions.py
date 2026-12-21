"""Plain-language descriptions of the player character builds, written for this mod from each build's picks.

They are not Revan619's words; Revan619's own one-line notes stay in the build's note. Each entry:
    tagline   who you are, one line
    plays     what a typical turn looks like
    compare   how it differs from the build it is most easily confused with
    range     melee | ranged          where you fight
    roles     damage, tank, leader    your job in the party (one or more)
    psyker    yes | no                uses psychic powers
    level     beginner | standard | advanced    how forgiving it is (from Revan619's own ratings where the sheet gives one)
After editing, run revan_pc_import.py again: it copies these into builds/pc-*.txt, which the compiler reads.
Check what an ability does with tools/describe.py before naming it here.
"""

DESCRIPTIONS = {
    "arch-cardinal": dict(
        tagline="A blood-soaked priest who dances through the enemy line with blades.",
        plays="Bladedancer melee: dash from enemy to enemy, and every hit piles wounds and traumas on them. "
              "The Executioner side turns that suffering into more damage and fear. Priest litanies "
              "(Hatred, Purification) buff you before you dive in.",
        compare="Same archetypes as Revan's Pyromancer, but no psychic powers: your damage comes from blades and "
                "stacking injuries, not fire, so there is no risk of Perils of the Warp.",
        range="melee", roles="damage", psyker="no", level="standard"),
    "revans-pyromancer": dict(
        tagline="A fire witch who fights up close and sets everything around you ablaze.",
        plays="Bladedancer melee with Pyromancy: your fire powers set enemies burning, Inflame and Firestorm punish "
              "everything that already burns, and blade attacks and Executioner talents finish the injured. Built to "
              "carry fights on its own.",
        compare="Same archetypes as Arch-Cardinal, but you are a Sanctioned Psyker: most damage is fire, and psychic "
                "powers can trigger Perils of the Warp. Revan619 notes Owlcat has nerfed it several times.",
        range="melee", roles="damage", psyker="yes", level="advanced"),
    "argenta-at-home": dict(
        tagline="A war-priest with a heavy weapon who rains bullets on the battlefield.",
        plays="Soldier into Arch-Militant with heavy weapons: get into position and unload with Rapid Fire and "
              "Concentrated Fire. Arch-Militant's heroic act, Steady Superiority, gives you an extra attack every "
              "turn. Simple turns: position, then shoot.",
        compare="Unlike The Tax Man and Ecclesiarchy Hierophant there is no target marking: you just bring the "
                "biggest gun. Named after Sister Argenta, who fights the same way.",
        range="ranged", roles="damage", psyker="no", level="standard"),
    "ecclesiarchy-hierophant": dict(
        tagline="A preacher with a bolter and a flamer who hunts the enemy's most dangerous fighters.",
        plays="Soldier into Bounty Hunter: mark the most dangerous enemy as your prey, bring it down (Claim the "
              "Bounty finishes off marked prey and gives AP back), and keep going. The flamer clears packs of weaker "
              "enemies. Priest litanies buff you.",
        compare="Same archetypes as The Tax Man, but bolter and flamer with priest litanies instead of lasgun and "
                "shotgun with Arbitrator law talents.",
        range="ranged", roles="damage", psyker="no", level="standard"),
    "tax-man": dict(
        tagline="An Adeptus Arbites judge who collects what the enemy owes, with a lasgun and a shotgun.",
        plays="Soldier into Bounty Hunter: mark an enemy as your prey, kill it for the bounty rewards, and finish "
              "targets at close range with Double Slug and Grisly Adjudication. The Arbitrator origin adds shotgun and law-and-order talents.",
        compare="Same archetypes as Ecclesiarchy Hierophant, but lasgun and shotgun with Arbites flavour instead of "
                "bolter, flamer and prayers.",
        range="ranged", roles="damage", psyker="no", level="standard"),
    "commissar-general": dict(
        tagline="A Commissar who leads from the front with a pistol and keeps the troops in line.",
        plays="Officer into Master Tactician: most turns go into giving allies extra moves and buffs (Move, Move, "
              "Move!, Inspire), then you shoot with your pistol. Your heroic act, Orchestrated Firestorm, sets up one "
              "big coordinated volley. You win by making the rest of the party act more.",
        compare="Unlike Trench Strategist you buff specific allies and set up one big coordinated volley, instead of "
                "placing zones on the battlefield.",
        range="ranged", roles="leader", psyker="no", level="standard"),
    "trench-strategist": dict(
        tagline="An Imperial Guard commander who wins battles with a plan.",
        plays="Officer into Grand Strategist: mark out combat areas on the battlefield, then use stratagems to "
              "strengthen them (Combat Locus doubles an area's bonuses, Blitz moves allies into it, Killzone weakens "
              "the enemies inside), and hand out extra moves with officer orders. You stay behind the line and make "
              "everyone better.",
        compare="Unlike Commissar General you shape the battlefield with areas rather than buffing one ally at a "
                "time. Revan619 calls it a new-player friendly buffer.",
        range="ranged", roles="leader", psyker="no", level="beginner"),
    "star-child": dict(
        tagline="The Emperor's chosen: an arc-rifle gunner who calls down holy psychic power.",
        plays="Soldier into Master Tactician as a Sanctic psyker: buff the team (Inspire, Linchpin), then charge up "
              "huge hits with Hammer of the Emperor and your arc rifle.",
        compare="Revan619 calls it the highest end-game damage build, but it peaks in act 3, so the early "
                "game is slower. Spells & Shells is the simpler gun-and-psyker option.",
        range="ranged", roles="damage, leader", psyker="yes", level="advanced"),
    "spells-and-shells": dict(
        tagline="A gun wizard: guns first, fire spells second.",
        plays="Soldier into Arch-Militant with Pyromancy and Sanctic powers: shoot with Rapid Fire most turns, and add "
              "Firestorm or Molten Beam when enemies bunch up.",
        compare="Simpler than The Star Child: straightforward damage from the start instead of team buffs and a late "
                "payoff. Revan619 calls it very new-player friendly.",
        range="ranged", roles="damage", psyker="yes", level="beginner"),
    "navy-breacher": dict(
        tagline="A void-ship boarding officer who kicks the door in first.",
        plays="Warrior into Arch-Militant in heavy armour with a melee weapon: charge in (Daring Breach, Reckless Rush), "
              "hit hard and soak the return fire. Late in the build Taunting Scream pulls enemies onto you. "
              "Tough and simple.",
        compare="Unlike Land Raider Redeemer there are no psychic powers: pure weapon fighting. "
                "Revan619 calls it new-player friendly.",
        range="melee", roles="tank, damage", psyker="no", level="beginner"),
    "land-raider-redeemer": dict(
        tagline="A walking flamethrower: a psyker in heavy armour who burns everything nearby.",
        plays="Warrior into Executioner as a Pyromancer: wade into the enemy, set them on fire with your Pyromancy, "
              "let Inflame and Firestorm punish everything that is burning, and soak the hits with heavy armour and a "
              "shield.",
        compare="Unlike Imperial Navy Breacher, fire powers do much of the damage. Revan619 calls it very new-player "
                "friendly.",
        range="melee", roles="tank, damage", psyker="yes", level="beginner"),
    "fist-of-the-emperor": dict(
        tagline="A war-priest with a giant hammer and a lot of faith.",
        plays="Zealot into Arch-Militant: pull enemies to you with Come and Be Judged!, then smash them with a "
              "two-handed hammer while litanies and heavy armour keep you standing. The biggest blows (Sundering "
              "Throw, Shattering) come late in the build.",
        compare="Unlike Saint's Bulwark it is all-in damage instead of protecting the team.",
        range="melee", roles="damage", psyker="no", level="standard"),
    "saints-bulwark": dict(
        tagline="A living shield of faith who keeps every enemy's attention on you.",
        plays="Zealot into Vanguard as a Sanctic psyker with a hammer in each hand: taunting talents draw enemies onto "
              "you, Defensive Stance helps you parry, and Shield of the Emperor protects your allies; later, Hammer of "
              "the Emperor makes their next hits stronger.",
        compare="Unlike Fist of the Emperor your job is to take the punishment, not to deal the most damage.",
        range="melee", roles="tank", psyker="yes", level="standard"),
    "lightning-assassin": dict(
        tagline="A precise killer with an arc rifle who deletes one target at a time.",
        plays="Operative into Assassin: analyse enemies to expose their weak spots, make them bleed with Death "
              "Whisper, and finish one target with Dispatch, your heroic act, for a huge hit. Works best picking off "
              "targets on the edge of the fight.",
        compare="Revan619 calls it very strong, but it rewards planning each kill.",
        range="ranged", roles="damage", psyker="no", level="advanced"),
    "primaris-rogue-witch": dict(
        tagline="A mind witch with a staff who tears enemies apart with psychic power.",
        plays="Operative into Overseer as a Telepath: weaken and expose enemies, then hit them with psychic powers, "
              "Pyromancy and Biomancy early and Psychic Assault and Mind Rupture later.",
        compare="Revan619 calls it very overpowered, but it relies almost entirely on psychic powers, so Perils of the "
                "Warp is a real risk. Spells & Shells mixes in guns instead.",
        range="ranged", roles="damage", psyker="yes", level="advanced"),
}
