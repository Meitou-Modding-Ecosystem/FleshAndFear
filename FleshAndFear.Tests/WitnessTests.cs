using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Crime;

namespace FleshAndFear.Tests;

/// <summary>
/// NPCs who see what the players' people do (<see cref="Witnesses"/>).
/// </summary>
public sealed class WitnessTests
{
    const int Doers = 0, Town = 1, Foes = 2;

    sealed record Scene(World World, Witnesses System, CharacterId Doer, CharacterId Victim, CharacterId Witness)
    {
        public Grudge? Grudge => Of(Witness);

        public Grudge? Of(CharacterId who) => System.Grudges.Find(Cold(who).LastingId, Cold(Doer).LastingId);

        public CharacterCold Cold(CharacterId id) => World.Characters.Cold(id.Slot)!;

        /// <summary>
        /// The tick stays 0, so each call is an update.
        /// </summary>
        public void Update() => System.SlowWorld(World);

        public void Hit(CharacterId from, CharacterId to) => System.HitResolved(World, new(0, CombatHitSource.Melee, from, to, 0, 0, 0,
            new HitDamage(40, 0, 0), default, default, default, 0, 0, false, true, true, Cold(to).Medical!.Incapacitated));

        public void Beat()
        {
            Hit(Doer, Victim);
            Cold(Victim).Medical!.KnockOut(300, new List<MedicalEvent>());
            Update();
        }

        public void Kill()
        {
            Hit(Doer, Victim);
            Cold(Victim).Medical!.Kill();
            Update();
        }
    }

    static Scene New(FleshAndFearSettings? settings = null, bool sees = true)
    {
        var factions = Enumerable.Range(0, 3).Select(k => new FactionData { Id = "f" + k, Name = "Faction " + k }).ToList();
        var relations = FactionRelations.Build(factions);
        relations.Set(Town, Foes, -100);
        relations.Set(Foes, Town, -100);
        var (world, _) = TestWorld.New();
        var system = new Witnesses(settings ?? new FleshAndFearSettings(), relations, (_, _, _) => sees);
        var doer = Put(world, Doers, new Vector3(0, 0, 0), player: true);
        world.LastingIds.GetOrGive(doer);
        return new Scene(world, system, doer, Put(world, Town, new Vector3(20, 0, 0)), Put(world, Town, new Vector3(100, 0, 0)));
    }

    static CharacterId Put(World world, int faction, Vector3 at, bool player = false)
    {
        var id = TestWorld.Put(world, player);
        world.Characters.Cold(id.Slot)!.Faction = faction;
        world.Characters.Next[id.Slot].Position = at;
        return id;
    }

    [Theory]
    [InlineData(-50, 50, true, Witnesses.Act.Flee)]
    [InlineData(-50, 50, false, Witnesses.Act.Back)]
    [InlineData(50, -20, true, Witnesses.Act.Follow)]
    [InlineData(50, -20, false, Witnesses.Act.Stare)]
    [InlineData(0, 40, true, Witnesses.Act.Mourn)]
    [InlineData(20, 5, true, Witnesses.Act.Stare)]
    [InlineData(0, 0, true, Witnesses.Act.Back)]
    public void What_a_witness_does_follows_its_temper(int bold, int warm, bool killed, Witnesses.Act act) =>
        Assert.Equal(act, Witnesses.Reaction(new Temper(bold, warm), killed));

    [Fact]
    public void Everyone_has_a_temper_of_its_own_that_never_changes_and_every_act_turns_up()
    {
        var all = Enumerable.Range(1, 2000).Select(k => Temper.Own(new LastingId((ulong)k))).ToList();
        Assert.All(all, t => Assert.True(Math.Abs(t.Bold) <= 100 && Math.Abs(t.Warm) <= 100));
        Assert.Equal(all, Enumerable.Range(1, 2000).Select(k => Temper.Own(new LastingId((ulong)k))));
        foreach (var act in Enum.GetValues<Witnesses.Act>())
            Assert.InRange(all.Count(t => Witnesses.Reaction(t, killed: true) == act), 100, 1200);
    }

    [Fact]
    public void A_killing_is_remembered_longer_than_a_beating_and_both_are_forgotten()
    {
        var beaten = New();
        beaten.Beat();
        Assert.False(beaten.Grudge!.Killed);
        Assert.Equal(1, beaten.System.Acting);
        beaten.System.Grudges.Pass(Witnesses.BeatingHours + 1);
        Assert.Null(beaten.Grudge);

        var killed = New();
        killed.Kill();
        Assert.True(killed.Grudge!.Killed);
        killed.System.Grudges.Pass(Witnesses.BeatingHours + 1);
        Assert.NotNull(killed.Grudge);
        killed.System.Grudges.Pass(Witnesses.KillingHours);
        Assert.Equal(0, killed.System.Grudges.Count);
    }

    [Fact]
    public void Finishing_off_someone_beaten_down_makes_it_a_killing()
    {
        var scene = New();
        scene.Beat();
        scene.Update();
        scene.Cold(scene.Victim).Medical!.Kill();
        scene.Update();
        Assert.True(scene.Grudge!.Killed);
        Assert.Equal(1, scene.System.Acting);
    }

    [Fact]
    public void The_one_beaten_down_remembers_it_too()
    {
        var scene = New();
        scene.Beat();
        Assert.NotNull(scene.Of(scene.Victim));

        scene.Kill();
        Assert.Null(scene.Of(scene.Victim));
    }

    [Fact]
    public void An_unseen_deed_leaves_no_witness()
    {
        var scene = New(sees: false);
        scene.Kill();
        Assert.Equal(0, scene.System.Grudges.Count);
    }

    [Fact]
    public void Self_defence_and_an_enemys_fall_are_minded_by_nobody()
    {
        var defence = New();
        defence.Hit(defence.Victim, defence.Doer);
        defence.Kill();
        Assert.Equal(0, defence.System.Grudges.Count);

        var enemy = New();
        enemy.Cold(enemy.Victim).Faction = Foes;
        enemy.Kill();
        Assert.Equal(0, enemy.System.Grudges.Count);
    }

    [Fact]
    public void Whoever_strikes_back_did_not_start_it()
    {
        // The first blow landed.
        var landed = New();
        landed.Hit(landed.Doer, landed.Victim);
        landed.Hit(landed.Victim, landed.Doer);
        landed.Kill();
        Assert.NotNull(landed.Grudge);

        // The first blow was blocked, but the law took it for an assault.
        var blocked = New();
        blocked.Hit(blocked.Victim, blocked.Doer);
        blocked.System.CrimeNoted(blocked.World, new CrimeEvent(0, CrimeEventKind.Pending, blocked.Doer, CrimeCode.Assault, Town, 0, CharacterId.None) { Victim = blocked.Victim });
        blocked.Hit(blocked.Victim, blocked.Doer);
        blocked.Kill();
        Assert.NotNull(blocked.Grudge);
    }

    [Theory]
    [InlineData(FundamentalType.LawEnforcement)]
    [InlineData(FundamentalType.Military)]
    [InlineData(FundamentalType.Bandit)]
    [InlineData(FundamentalType.Slaver)]
    public void Those_who_live_by_the_sword_are_left_to_the_game(FundamentalType type)
    {
        var scene = New();
        scene.Cold(scene.Witness).NpcClass = type;
        scene.Kill();
        Assert.Null(scene.Grudge);
        Assert.Equal(0, scene.System.Acting);
    }

    [Fact]
    public void Slaves_prisoners_sleepers_and_the_players_own_are_no_witnesses()
    {
        foreach (var change in new Action<CharacterCold>[]
                 {
                     c => c.SlaveState = 1, c => c.InSomething = Meitou.Simulation.Locks.HeldState.Imprisoned,
                     c => c.InSomething = Meitou.Simulation.Locks.HeldState.Bed, c => c.IsPlayer = true, c => c.Medical!.KnockOut(300, new List<MedicalEvent>()),
                 })
        {
            var scene = New();
            change(scene.Cold(scene.Witness));
            scene.Kill();
            Assert.Null(scene.Grudge);
        }
    }

    [Fact]
    public void Nothing_happens_with_the_setting_off()
    {
        var scene = New(new FleshAndFearSettings { Witnesses = false });
        scene.Kill();
        Assert.Equal(0, scene.System.Grudges.Count);
        Assert.Equal(0, scene.System.Acting);
    }

    [Fact]
    public void Grudges_are_saved_and_loaded_as_they_were()
    {
        var scene = New();
        scene.Kill();
        var stream = new MemoryStream();
        scene.System.Write(stream);
        stream.Position = 0;
        var other = new Witnesses(new FleshAndFearSettings());
        other.Read(stream);

        Assert.Equal(scene.System.Grudges.Count, other.Grudges.Count);
        Assert.Equal(HashOf(scene.System.Grudges), HashOf(other.Grudges));

        var newer = new MemoryStream(BitConverter.GetBytes(Grudges.SaveVersion + 1));
        other.Read(newer);
        Assert.Equal(0, other.Grudges.Count);
    }

    [Fact]
    public void Only_so_many_grudges_are_kept_and_those_of_the_gone_are_dropped()
    {
        var grudges = new Grudges();
        for (int k = 1; k <= Grudges.Most + 50; k++) grudges.Add(new LastingId((ulong)k), new LastingId(9999), true, default, k, 0);
        Assert.Equal(Grudges.Most, grudges.Count);
        Assert.Null(grudges.Find(new LastingId(1), new LastingId(9999)));

        grudges.Keep([new LastingId(100), new LastingId(9999)]);
        Assert.Equal(1, grudges.Count);
        grudges.Keep([new LastingId(100)]);
        Assert.Equal(0, grudges.Count);
    }

    static ulong HashOf(Grudges grudges)
    {
        var hasher = new StateHasher();
        grudges.Hash(ref hasher);
        return hasher.Value;
    }
}
