using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using China1.Core;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
    checks++;
}
void U16(byte[] target, int offset, int value) => BinaryPrimitives.WriteUInt16LittleEndian(target.AsSpan(offset, 2), (ushort)value);
void U32(byte[] target, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(offset, 4), value);
void I32(byte[] target, int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset, 4), value);
void F32(byte[] target, int offset, float value) => I32(target, offset, BitConverter.SingleToInt32Bits(value));

Check(ClientProfiles.All.Count == 2, "two exact supplied client profiles registered");
Check(ClientProfiles.Find(ClientProfiles.OctoberUpdate.Sha256) == ClientProfiles.OctoberUpdate, "updated client hash selects updated profile");
Check(ClientProfiles.Find("00") is null, "unknown client hash is rejected");
Check(ClientProfiles.OctoberUpdate.Addresses.CharactersPointer != ClientProfiles.Original.Addresses.CharactersPointer &&
      ClientProfiles.OctoberUpdate.Addresses.Terrain - ClientProfiles.Original.Addresses.Terrain !=
      ClientProfiles.OctoberUpdate.Addresses.Map - ClientProfiles.Original.Addresses.Map,
    "updated profile uses explicit non-uniform address mapping");

var heroA = new byte[ClientLayout.CharacterSize];
var heroB = new byte[ClientLayout.CharacterSize];
Encoding.ASCII.GetBytes("NaMsHuD\0").CopyTo(heroA, ClientLayout.Name);
heroA.CopyTo(heroB, 0);
heroA[ClientLayout.Live] = heroB[ClientLayout.Live] = 1;
U16(heroA, ClientLayout.ObjectKey, 17); U16(heroB, ClientLayout.ObjectKey, 17);
I32(heroA, ClientLayout.TileX, 12); I32(heroB, ClientLayout.TileX, 12);
I32(heroA, ClientLayout.TileY, 34); I32(heroB, ClientLayout.TileY, 34);
F32(heroA, 0x40c, 1250); F32(heroA, 0x410, 3450); F32(heroA, 0x414, 20); heroA.CopyTo(heroB, 0);
var attributes = new byte[17]; attributes[0] = 3; U16(attributes, 3, 400); U32(attributes, 9, 900); U32(attributes, 13, 1000);
var identity = ClientDecoders.Identity(heroA, heroB, attributes, attributes);
Check(identity is { Nickname: "NaMsHuD", ClassId: 3, Level: 400, Experience: 900, NextExperience: 1000 }, "stable local character identity decoded");
var tornAttributes = (byte[])attributes.Clone(); tornAttributes[3]++;
Check(ClientDecoders.Identity(heroA, heroB, attributes, tornAttributes) is null, "torn identity sample rejected");
Check(ClientDecoders.HeroPosition(heroA, heroB) is { X: 1250, Y: 3450, Z: 20 }, "stable hero world position decoded");

var statBytes = new byte[64];
for (int i = 0; i < 5; i++) U16(statBytes, i * 2, 100 + i);
U32(statBytes, 16, 5000); U32(statBytes, 24, 6000); U32(statBytes, 60, 7000);
Check(ClientDecoders.Stats(statBytes, statBytes) is { Strength: 100, Agility: 101, Vitality: 102, Energy: 103, Command: 104, MaximumHealth: 5000, MaximumMana: 6000, MaximumAgility: 7000 }, "independent stat block decoded");
var tornStats = (byte[])statBytes.Clone(); tornStats[4]++;
Check(ClientDecoders.Stats(statBytes, tornStats) is null, "torn stat block rejected without affecting identity");

var equipment = new byte[ClientLayout.EquipmentCount * ClientLayout.EquipmentItemSize];
for (int slot = 0; slot < ClientLayout.EquipmentCount; slot++) BinaryPrimitives.WriteInt16LittleEndian(equipment.AsSpan(slot * ClientLayout.EquipmentItemSize, 2), -1);
U16(equipment, 0, 19); I32(equipment, 2, 13 << 3 | 4 | 128); equipment[0x16] = 80; equipment[0x17] = 3; equipment[0x18] = 1;
var gear = ClientDecoders.DecodeEquipment(equipment, equipment, type => type == 19 ? "Test sword" : null);
Check(gear.Items.Single() is { Slot: 0, Type: 19, Level: 13, Name: "Test sword", Durability: 80, Skill: true, Luck: true, ExcellentFlags: 3, AncientVersion: 1 }, "local equipment identity and packed options decoded");
var tornGear = (byte[])equipment.Clone(); tornGear[0x17]++;
bool gearRejected = false; try { ClientDecoders.DecodeEquipment(equipment, tornGear); } catch (InvalidDataException) { gearRejected = true; }
Check(gearRejected, "changing equipment record rejected");

var table = new byte[ClientLayout.CharacterTableSize];
heroB.CopyTo(table, 0);
int other = ClientLayout.CharacterSize;
table[other + ClientLayout.Live] = 1; table[other + ClientLayout.Visible] = 1; table[other + ClientLayout.Kind] = 1; table[other + 0x17] = 2;
Encoding.ASCII.GetBytes("Opponent\0").CopyTo(table, other + ClientLayout.Name);
U16(table, other + ClientLayout.ObjectKey, 400); I32(table, other + ClientLayout.TileX, 13); I32(table, other + ClientLayout.TileY, 34);
F32(table, other + 0x40c, 1350); F32(table, other + 0x410, 3450); F32(table, other + 0x414, 20);
U32(table, other + 0x8c, 12345); U32(table, other + 0x90, 700);
U16(table, other + 0x124, 0x63f + 99); table[other + 0x126] = 7;
var nearby = ClientDecoders.NearbyPlayers(table, table, 0, new Position(1250, 3450, 20)).Single();
Check(nearby is { ObjectId: 400, ReceivedName: "Opponent", ClassId: 2, Level: null, ReceivedHealth: 12345, ReceivedMana: 700 }, "received opponent fields decoded without invented level");
Check(Math.Abs(nearby.DistanceTiles!.Value - 1) < .001, "nearby distance derives from stable world positions");
Check(nearby.VisualEquipment?.Single() is { Type: 99, Level: 7, VisualOnly: true }, "received visual gear stays explicitly visual-only");

var damage = new byte[ClientLayout.DamagePointCount * ClientLayout.DamagePointStride];
damage[0] = 1; U32(damage, 4, 500); F32(damage, 0x10, 50); F32(damage, 0x14, 1350); F32(damage, 0x18, 3450); F32(damage, 0x1c, 20); F32(damage, 0x20, 0); F32(damage, 0x24, 1); F32(damage, 0x28, .6f); F32(damage, 0x54, 10);
Check(ClientDecoders.DamagePoints(damage, damage).Single() is { Damage: 500, Kind: "excellent" }, "outgoing excellent damage visual decoded");
var incoming = (byte[])damage.Clone(); F32(incoming, 0x20, 1); F32(incoming, 0x24, 0); F32(incoming, 0x28, 0);
Check(ClientDecoders.DamagePoints(incoming, incoming).Count == 0, "incoming red number excluded from outgoing damage");

var drops = new byte[ClientLayout.DropCount * ClientLayout.DropSize];
drops[0x70] = 1; drops[0x78] = 1; U16(drops, 2, 41); I32(drops, 4, 5 << 3); F32(drops, 0x174, 1300); F32(drops, 0x178, 3450); F32(drops, 0x17c, 20);
var drop = ClientDecoders.GroundItems(drops, drops, type => type == 41 ? "Jewel of Bless" : null).Single();
Check(drop is { Slot: 0, Type: 41, Level: 5, Name: "Jewel of Bless", Visible: true }, "ground item identity and position decoded");
Check(ValuableLoot.Match("Jewel of Bless", 0) == "jewel-bless" && ValuableLoot.Match("Devil's Key", 6) == "devil-key-6", "valuable loot identifiers preserved");

var pickupSettings = new PickupSettings(true, new HashSet<string> { "jewel-bless" }, RadiusTiles: 3);
var pickup = new PickupController();
var firstPlan = pickup.Plan(pickupSettings, new Position(1250, 3450, 20), [drop], true, true, false, false);
Check(firstPlan.Status == "target-settling", "pickup requires consecutive stable target samples");
var readyPlan = pickup.Plan(pickupSettings, new Position(1250, 3450, 20), [drop], true, true, false, false);
Check(readyPlan.Status == "ready", "stable eligible first drop becomes ready");
pickup.RecordAttempt(drop, true, true, DateTimeOffset.UtcNow, pickupSettings);
pickup.Observe([], DateTimeOffset.UtcNow.AddSeconds(1));
Check(pickup.History.Last() is { Status: "drop-disappeared", CollectionConfirmed: false }, "drop disappearance remains unconfirmed collection");

var validated = new China1Settings(Accent: "bad", NearbyLimit: 99, EnemySort: "wrong", Notifications: new(LeadMinutes: 999, Opacity: 5, DurationSeconds: 1), EnemyOverlay: new(Opacity: 0), Pickup: new(true, new HashSet<string> { "jewel-bless", "bogus" }, 1, 99, 8)).Validate();
Check(validated is { Accent: "#8B7CFF", NearbyLimit: 5, EnemySort: "distance" }, "invalid presentation settings normalized");
Check(validated.EffectivePickup.Filters.SetEquals(new[] { "jewel-bless" }) && validated.EffectivePickup.IntervalMilliseconds == 250 && validated.EffectivePickup.RadiusTiles == 3, "pickup settings bounded and unknown filters removed");

var combat = new CombatSession();
var at = DateTimeOffset.UtcNow; combat.Record("session", 400, 500, at); combat.Record("session", 400, 250, at.AddSeconds(1));
Check(combat.Snapshot(at.AddSeconds(1)).Single() is { ObjectId: 400, TotalDamage: 750, HitCount: 2 }, "observed damage session aggregates per stable object");
combat.Reset("new-session"); Check(combat.Snapshot(at).Count == 0, "combat data never crosses sessions");

var schedule = new EventSchedule([new ScheduledEvent("test", "Test event", "Starts", [new TimeOnly(10, 0)], 0, 10, null)], TimeZoneInfo.Utc);
var delivered = new HashSet<string>();
var due = schedule.Due(new DateTimeOffset(2026, 10, 13, 9, 50, 0, TimeSpan.Zero), 10, delivered, TimeSpan.FromSeconds(1));
Check(due.Single() is { EventId: "test", Name: "Test event" }, "event reminder fires at configured lead time");
delivered.Add(due.Single().Key);
Check(schedule.Due(new DateTimeOffset(2026, 10, 13, 9, 50, 0, TimeSpan.Zero), 10, delivered, TimeSpan.FromSeconds(1)).Count == 0, "delivered event reminder does not repeat");
Check(schedule.Next("test", new DateTimeOffset(2026, 10, 13, 10, 1, 0, TimeSpan.Zero))?.StartsAt == new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.Zero), "next event rolls to following day");

foreach (string path in args)
{
    string hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    var profile = ClientProfiles.Find(hash);
    Check(profile is not null, $"supplied executable hash recognized: {Path.GetFileName(path)}");
    var bytes = File.ReadAllBytes(path);
    int pe = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3c, 4));
    uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(pe + 24 + 56, 4));
    Check(imageSize == profile!.Addresses.ImageSize, $"PE image size matches profile {profile.Id}");
    int proofOffset = VirtualAddressToFileOffset(bytes, profile.Addresses.DeathProofAddress - profile.Addresses.ImageBase);
    Check(bytes.AsSpan(proofOffset, profile.Addresses.DeathProof.Length).SequenceEqual(profile.Addresses.DeathProof), $"death-handler proof matches {profile.Id}");
}

Console.WriteLine($"{checks}/{checks} China#1 checks passed. Live Windows/game verification is separate.");

static int VirtualAddressToFileOffset(byte[] image, uint rva)
{
    int pe = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(0x3c, 4));
    int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 6, 2));
    int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 20, 2));
    int sections = pe + 24 + optionalSize;
    for (int i = 0; i < sectionCount; i++)
    {
        int at = sections + i * 40;
        uint virtualSize = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 8, 4));
        uint virtualAddress = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 12, 4));
        uint rawSize = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 16, 4));
        uint rawOffset = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 20, 4));
        if (rva >= virtualAddress && rva < virtualAddress + Math.Max(virtualSize, rawSize)) return checked((int)(rawOffset + rva - virtualAddress));
    }
    throw new InvalidDataException("RVA is outside PE sections.");
}
