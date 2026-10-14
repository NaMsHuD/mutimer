namespace MuTimer.PacketDiagnostics;

internal static class SelfTest
{
    public static void Run()
    {
        int checks = 0;
        void Check(bool test, string label) { if (!test) throw new Exception(label); checks++; }
        bool Parse(byte[] frame, uint opcode) => FrameDiagnostics.TryParse(frame, opcode, out _, out _);
        Check(Parse([0xc1, 5, 0xdc, 1, 2], 0xdc), "C1 frame");
        Check(Parse([0xc2, 0, 6, 0xf7, 1, 2], 0xf7), "C2 frame");
        byte[] large = new byte[300]; large[0] = 0xc2; large[1] = 1; large[2] = 44; large[3] = 0x42;
        Check(Parse(large, 0x42), "C2 network-order length");
        Check(!Parse([0xc1, 6, 0xdc, 1, 2], 0xdc), "Truncated C1");
        Check(!Parse([0xc2, 6, 0, 0xdc, 1, 2], 0xdc), "Wrong-endian C2");
        Check(!Parse([0xc3, 5, 0xdc, 1, 2], 0xdc), "Encoded C3 rejected");
        Check(!Parse([0xc4, 0, 5, 0xdc, 1], 0xdc), "Encoded C4 rejected");
        Check(!Parse([0xc1, 3, 0xdc], 0x11), "Opcode disagreement rejected");
        Check(!Parse([0xc2, 0, 3], 0), "Incomplete C2");
        using (var counter = new FrameDiagnostics("unused", [0xdc], capacity: 1, startWriter: false))
        {
            counter.Observe(1, 0xdc, 0, [0xc1, 3, 0xdc], 10);
            counter.Observe(1, 0xdc, 0, [0xc1, 3, 0xdc], 20);
            counter.Observe(1, 0xdc, 0, null, 30);
            counter.Observe(1, 0xdc, 0, [0xc3, 3, 0xdc], 40);
            Check(counter.Seen == 4 && counter.Valid == 2 && counter.QueueDrops == 1 && counter.ReadFailures == 1 && counter.InvalidFrames == 1, "Drop accounting");
            Check(counter.OpcodeCounts["DC"] == 2 && counter.HeaderCounts["C1"] == 2, "Counts independent of logging drops");
        }
        string path = Path.Combine(Path.GetTempPath(), $"mutimer-packet-check-{Guid.NewGuid():N}.jsonl");
        var logger = new FrameDiagnostics(path, [0xdc]);
        logger.Observe(1, 0xdc, 0, [0xc1, 3, 0xdc], 0);
        logger.Observe(1, 0x00, 0, [0xc1, 3, 0x00], 0);
        logger.Dispose();
        string[] lines = File.ReadAllLines(path);
        Check(logger.Saved == 2 && lines.Length == 2, "Writer drained before summary");
        Check(lines[0].Contains("C103DC") && lines[1].Contains("\"Hex\":null"), "Payload allowlist");
        File.Delete(path);
        var damage = PlayerTestPreparation.DecodeCombat([0xc1, 14, 0xdc, 0x81, 0x23, 0x45, 0x67, 0xc2, 0x89, 0xab, 0x01, 0x02, 0x03, 0x04]);
        Check(damage is { VictimId: 0x123, Damage: 0x01024567, SdDamage: 0x030489ab, Flags: 0xc2, AttackerId: null }, "Exact damage word order, victim mask and unknown attacker");
        var death = PlayerTestPreparation.DecodeCombat([0xc1, 9, 0x17, 0x01, 0x23, 0, 40, 0x04, 0x56]);
        Check(death is { VictimId: 0x123, DeathParameter: 40, UnprovenObjectReference: 0x456, AttackerId: null }, "Death object reference never promoted to attacker");
        Check(PlayerTestPreparation.DecodeCombat([0xc1, 7, 0x17, 0, 1, 0, 2]) is {UnprovenObjectReference: null}, "Short death frame omits absent object reference");
        Check(PlayerTestPreparation.DecodeCombat([0xc1, 3, 0xdc]) is null, "Truncated damage is not decoded");
        Check(PlayerTestPreparation.DecodeCombat([0xc2, 0, 6, 0xdc, 0, 0]) is null, "Unverified C2 combat layout is not inferred");
        var now=DateTimeOffset.UtcNow;
        System.Text.Json.JsonElement Receipt(int restores=0,int hero=22,int ageMinutes=0,string? combatError=null)=>System.Text.Json.JsonSerializer.SerializeToElement(new{stage="revalidate",pid=1,heroId=hero,targetHealthy=true,attached=true,failure=(string?)null,exited=false,cancelled=false,validFrames=2,restoreFailures=restores,firstChanceExceptions=0,readFailures=0,invalidFrames=0,queueDrops=0,writerUnpersisted=0,writerError=(string?)null,combatLogError=combatError,ended=now.AddMinutes(-ageMinutes)});
        bool Accept(System.Text.Json.JsonElement receipt){try{LiveCaptureGuard.RequirePassedRevalidation(receipt,1,22,now);return true;}catch(InvalidDataException){return false;}}
        Check(Accept(Receipt()),"Healthy recent idle check permits capture");
        Check(!Accept(Receipt(restores:1)),"Restoration failure blocks long capture");
        Check(!Accept(Receipt(hero:23)),"Different player ID blocks long capture");
        Check(!Accept(Receipt(ageMinutes:21)),"Stale idle check blocks long capture");
        Check(!Accept(Receipt(combatError:"writer failed")),"Combat logging failure blocks long capture");
        Check(MuTimer.BlessClientProfile.OctoberUpdate.Key==0x7a&&MuTimer.BlessClientProfile.OctoberUpdate.MonsterType==0x80,"October lookup profile uses exact object/type offsets");
        Check(Native.ValidReadRange(0x90000000,64),"LARGEADDRESSAWARE buffer above 2 GiB accepted");
        Check(Native.ValidReadRange(0xffff0000,64),"Unsigned upper x86 address is not sign-truncated");
        Check(!Native.ValidReadRange(0xfffffff0,64),"Read cannot wrap the four-GiB boundary");
        Check(!Native.ValidReadRange(0x1000,32)&&!Native.ValidReadRange(0x10000,65536),"Low and oversized read ranges rejected");
        Console.WriteLine($"PASS {checks} decoded-frame checks");
    }
}
