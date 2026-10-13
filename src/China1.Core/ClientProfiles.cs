using System.Security.Cryptography;

namespace China1.Core;

public sealed record ClientAddresses(
    uint ImageBase,
    uint ImageSize,
    uint CharactersPointer,
    uint HeroPointer,
    uint AttributesPointer,
    uint Map,
    uint Scene,
    uint TextTree,
    uint MachinePointer,
    uint ModelsPointer,
    uint DamagePoints,
    uint Drops,
    uint ItemNamesPointer,
    uint Terrain,
    uint NoticeCount,
    uint NoticeArray,
    uint NoticeDeadline,
    uint ServerGroup,
    uint ServerIndex,
    uint ServerNames,
    uint AncientPointer,
    uint AncientVtable,
    uint DeathProofAddress,
    byte[] DeathProof);

public sealed record ClientProfile(string Id, string Sha256, ClientAddresses Addresses)
{
    public bool MatchesHash(string hash) => Sha256.Equals(hash, StringComparison.OrdinalIgnoreCase);
}

public static class ClientProfiles
{
    private static byte[] Hex(string value) => Convert.FromHexString(value);

    public static readonly ClientProfile Original = new(
        "bless-reforged-2026-10-08",
        "cb4d0f113c2683409bfde3899beccb35eab21e49d6d65036cbbda2ca771c1bb7",
        new(
            0x00400000, 0x08858000, 0x077c2860, 0x077c2864, 0x0851c970,
            0x009ea03c, 0x009ea174, 0x0851c988, 0x0851c96c, 0x05ae35b8,
            0x084abce8, 0x085e1fd8, 0x084b9954, 0x089b2490,
            0x0859d428, 0x0859d430, 0x085b0110,
            0x009ea170, 0x009ea2d4, 0x08b1eb30,
            0x00a07418, 0x008a4c5c,
            0x00651b4f,
            Hex("0fb64b030fb64304c1e10803c851e8ee86040069f870050000b800010000033d60287c07c747340000803f")));

    public static readonly ClientProfile OctoberUpdate = new(
        "bless-reforged-2026-10-13",
        "9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6",
        new(
            0x00400000, 0x0885e000, 0x077c8a40, 0x077c8a44, 0x08522b50,
            0x009eff2c, 0x009f0100, 0x08522b68, 0x08522b4c, 0x05ae9798,
            0x084b1ec8, 0x085e81b8, 0x084bfb34, 0x089b8668,
            0x085a3608, 0x085a3610, 0x085b62f0,
            0x009f00fc, 0x009f00d8, 0x08b24d48,
            0x00a0d308, 0x008aac7c,
            0x00655eef,
            Hex("0fb64b030fb64304c1e10803c851e85e87040069f870050000b800010000033d408a7c07c747340000803f")));

    public static IReadOnlyList<ClientProfile> All { get; } = [OctoberUpdate, Original];

    public static ClientProfile? Find(string sha256) => All.FirstOrDefault(profile => profile.MatchesHash(sha256));

    public static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}

public static class ClientLayout
{
    public const int CharacterSize = 0x570;
    public const int CharacterCount = 400;
    public const int CharacterTableSize = CharacterSize * CharacterCount;
    public const int DeathState = 0x34;
    public const int Name = 0x4a;
    public const int NameSize = 32;
    public const int ObjectKey = 0x7a;
    public const int Type = 0x80;
    public const int TileX = 0xb4;
    public const int TileY = 0xb8;
    public const int Live = 0x308;
    public const int Visible = 0x310;
    public const int Kind = 0x31a;
    public const int WorldScene = 5;
    public const int EquipmentItemSize = 0x65;
    public const int EquipmentCount = 12;
    public const int DamagePointStride = 0x84;
    public const int DamagePointCount = 100;
    public const int DropSize = 0x2d0;
    public const int DropCount = 1000;
}
