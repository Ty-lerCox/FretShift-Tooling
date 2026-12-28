using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Engine;
using YARG.Core.Networking.Discovery;
using YARG.Core.Networking.Protocol;
using YARG.Core.Networking.Session;
using YARG.Core.Networking.Sync;
using YARG.Core.Networking.Transport;
using YARG.Core.Song;
using YARG.Online;
using YARG.Tour;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main(string[] args)
    {
        Console.WriteLine("=== FretShift Online Co-Op Phase A Validation Harness ===");
        string worktreeRoot = args.Length > 0 ? args[0] : @"C:\Dev\YARG-Online";

        RunSuite("Suite 1: Protocol Codec, Tailscale Endpoints & 1280B MTU", TestProtocolAndEndpoints);
        RunSuite("Suite 2: Real LiteNetLib Localhost UDP Loopback (Host + 2 Clients, 1000-Song Library)", TestRealUdpLoopback);
        RunSuite("Suite 3: 4-Peer Chaos Simulation (85ms RTT, +-25ms Jitter, 5% Loss, Stagger, Unison, Revive, Mid-Song Drop)", TestFourPeerChaosSimulation);
        RunSuite("Suite 4: 4-Machine SQLite Band/Account Isolation & Wager Refund Audit", () => TestSqliteBandAccountIsolationAndWagers(worktreeRoot));

        Console.WriteLine();
        Console.WriteLine($"TOTAL: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void RunSuite(string name, Action body)
    {
        Console.WriteLine($"\n--- {name} ---");
        try
        {
            body();
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"  [FAIL] Unhandled exception in {name}: {ex}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine($"  [PASS] {message}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  [FAIL] {message}");
        }
    }

    private static HashWrapper MakeHash(string seed)
    {
        return HashWrapper.Hash(Encoding.UTF8.GetBytes(seed));
    }

    // ------------------------------------------------------------------------
    // Suite 1: Binary codecs, Tailscale/LAN endpoint parsing, MTU ceiling
    // ------------------------------------------------------------------------
    private static void TestProtocolAndEndpoints()
    {
        // Tailscale CGNAT 100.64.0.0/10 detection
        Assert(NetworkEndpointDetector.IsTailscaleIPv4(IPAddress.Parse("100.64.0.1")), "100.64.0.1 detected as Tailscale IPv4");
        Assert(NetworkEndpointDetector.IsTailscaleIPv4(IPAddress.Parse("100.127.255.254")), "100.127.255.254 detected as Tailscale IPv4");
        Assert(!NetworkEndpointDetector.IsTailscaleIPv4(IPAddress.Parse("100.63.255.255")), "100.63.255.255 excluded from Tailscale CGNAT");
        Assert(!NetworkEndpointDetector.IsTailscaleIPv4(IPAddress.Parse("100.128.0.0")), "100.128.0.0 excluded from Tailscale CGNAT");
        Assert(!NetworkEndpointDetector.IsTailscaleIPv4(IPAddress.Parse("192.168.1.42")), "192.168.1.42 is LAN, not Tailscale");
        Assert(NetworkEndpointDetector.IsTailscaleIPv6(IPAddress.Parse("fd7a:115c:a1e0::1234")), "fd7a:115c:a1e0::1234 detected as Tailscale IPv6");
        Assert(NetworkEndpointDetector.IsPrivateLanIPv4(IPAddress.Parse("192.168.1.42")), "192.168.1.42 detected as private LAN IPv4");

        // Invite formatting & parsing (Tailscale IPv4, MagicDNS, IPv6)
        string invite = NetworkEndpointDetector.FormatInviteString("100.88.12.34", 27777, "k7m9q2");
        Assert(invite == "fretshift://100.88.12.34:27777?pin=K7M9Q2", $"Invite formatted cleanly: {invite}");
        var parsed = NetworkEndpointDetector.ParseInviteString(invite);
        Assert(parsed.IsValid && parsed.Host == "100.88.12.34" && parsed.Port == 27777 && parsed.Pin == "K7M9Q2",
            "Parsed fretshift:// Tailscale invite URI");

        var magic = NetworkEndpointDetector.ParseInviteString("livingroom-pc.tail1234.ts.net:28000 abcd42");
        Assert(magic.IsValid && magic.Host == "livingroom-pc.tail1234.ts.net" && magic.Port == 28000 && magic.Pin == "ABCD42",
            "Parsed MagicDNS host:port + PIN");

        var ipv6 = NetworkEndpointDetector.ParseInviteString("[fd7a:115c:a1e0::5]:27777?pin=ZZ99AA");
        Assert(ipv6.IsValid && ipv6.Host == "fd7a:115c:a1e0::5" && ipv6.Port == 27777 && ipv6.Pin == "ZZ99AA",
            "Parsed bracketed Tailscale IPv6 invite");

        // AudioHelpers.ToSongStems EliteDrums fix
        var eliteStems = Instrument.EliteDrums.ToSongStems().ToList();
        Assert(eliteStems.Count == 4 && eliteStems.Contains(SongStem.Drums1), "AudioHelpers.ToSongStems maps Instrument.EliteDrums cleanly");

        // Tailscale 1280B WireGuard MTU check on max-size LibraryManifestChunkPacket
        var entries = new List<LibraryManifestEntry>();
        for (int i = 0; i < OnlineProtocolConstants.MAX_LIBRARY_CHUNK_ENTRIES; i++)
        {
            entries.Add(new LibraryManifestEntry(MakeHash($"song-{i}"), 0x01FF, (uint) (1000 + i), (uint) (2000 + i)));
        }

        var chunk = new LibraryManifestChunkPacket
        {
            LibraryRevision = 7,
            ChunkIndex = 0,
            TotalChunks = 10,
            Entries = entries,
        };
        byte[] encodedChunk = OnlinePacketCodec.Encode(OnlinePacketType.LibraryManifestChunk, chunk.Serialize);
        Assert(encodedChunk.Length <= 1180, $"Max LibraryManifestChunkPacket ({encodedChunk.Length}B) fits safely under 1280B Tailscale MTU");
        Assert(OnlinePacketCodec.TryReadHeader(encodedChunk, out byte ver, out var type, out var reader) &&
               ver == OnlineProtocolConstants.PROTOCOL_VERSION && type == OnlinePacketType.LibraryManifestChunk,
            "Header decoded cleanly");
        var decodedChunk = LibraryManifestChunkPacket.Deserialize(ref reader);
        Assert(decodedChunk.Entries.Count == entries.Count && decodedChunk.Entries[17].Hash.Equals(entries[17].Hash),
            "LibraryManifestChunkPacket round-trip preserved 20B HashWrapper & metadata");

        // SongStartPacket with Day-1 Phase C PeerTimelineOffsetMs round-trip
        var startPkt = new SongStartPacket
        {
            RunId = Guid.NewGuid(),
            BaseStartServerMonoMs = 987654321,
            AuthoritativeBandStarThresholds = new[] { 10000, 25000, 50000, 85000, 130000, 185000 },
            PeerTimelineOffsets = new List<PeerTimelineOffsetEntry>
            {
                new(1, 0),
                new(2, 50),
                new(3, 65),
            },
        };
        byte[] startBytes = OnlinePacketCodec.Encode(OnlinePacketType.SongStart, startPkt.Serialize);
        OnlinePacketCodec.TryReadHeader(startBytes, out _, out _, out var sr);
        var startDec = SongStartPacket.Deserialize(ref sr);
        Assert(startDec.RunId == startPkt.RunId &&
               startDec.GetOffsetForPeer(1) == 0 &&
               startDec.GetOffsetForPeer(2) == 50 &&
               startDec.GetOffsetForPeer(3) == 65 &&
               startDec.AuthoritativeBandStarThresholds[5] == 185000,
            "SongStartPacket round-trip preserved BaseStartServerMonoMs, StarThresholds[6] & PeerTimelineOffsetMs[]");

        // LAN beacon encode/decode
        byte[] beaconBytes = OnlinePacketCodec.EncodeLanBeacon(27777, "The Midnight Chords", "HostPC", 2, 4, 3, true);
        Assert(OnlinePacketCodec.TryDecodeLanBeacon(beaconBytes, "192.168.1.10", out var beacon) &&
               beacon.BandName == "The Midnight Chords" && beacon.HostPort == 27777 && beacon.CurrentPeers == 2 && beacon.EraNumber == 3,
            "LAN discovery beacon round-trip succeeded");

        // Critical #1: Mode-matched remote BaseStats factory across ALL 9 ScoreCard game modes
        var modesToCheck = new (GameMode Mode, Instrument Inst, Type ExpectedType, float Percent, bool IsFc)[]
        {
            (GameMode.FiveFretGuitar, Instrument.FiveFretGuitar, typeof(YARG.Core.Engine.Guitar.GuitarStats), 0.985f, false),
            (GameMode.SixFretGuitar, Instrument.SixFretGuitar, typeof(YARG.Core.Engine.Guitar.GuitarStats), 1.0f, true),
            (GameMode.ProGuitar, Instrument.ProGuitar_22Fret, typeof(YARG.Core.Engine.Guitar.GuitarStats), 0.94f, false),
            (GameMode.FourLaneDrums, Instrument.ProDrums, typeof(YARG.Core.Engine.Drums.DrumsStats), 0.97f, false),
            (GameMode.FiveLaneDrums, Instrument.FiveLaneDrums, typeof(YARG.Core.Engine.Drums.DrumsStats), 1.0f, true),
            (GameMode.EliteDrums, Instrument.EliteDrums, typeof(YARG.Core.Engine.Drums.DrumsStats), 0.91f, false),
            (GameMode.Vocals, Instrument.Vocals, typeof(YARG.Core.Engine.Vocals.VocalsStats), 0.625f, false),
            (GameMode.PartyVocals, Instrument.Harmony, typeof(YARG.Core.Engine.Vocals.VocalsStats), 1.0f, true),
            (GameMode.ProKeys, Instrument.ProKeys, typeof(YARG.Core.Engine.Keys.KeysStats), 1.0f, true),
        };
        bool allModesValid = true;
        foreach (var (mode, inst, expectedType, pct, isFc) in modesToCheck)
        {
            var seat = new FinalSeatScoreSummary
            {
                SeatId = 1,
                OwnerPeerId = 2,
                DisplayName = "RemotePlayer",
                GameMode = mode,
                Instrument = inst,
                Difficulty = Difficulty.Expert,
                PersonalScore = 123456,
                BandBonusScore = 12000,
                Stars = 5,
                Percent = pct,
                NotesHit = isFc ? 200 : 180,
                TotalNotes = 200,
                MaxCombo = isFc ? 200 : 95,
                IsFc = isFc,
                IsScoreValid = true,
                StarPowerRevives = 1,
            };
            var st = OnlineRemoteStatsFactory.CreateStatsForSeat(seat);
            if (st == null || st.GetType() != expectedType)
            {
                allModesValid = false;
                break;
            }
            if (st is YARG.Core.Engine.Vocals.VocalsStats vs && Math.Abs(vs.Percent - pct) > 0.002f)
            {
                allModesValid = false;
                break;
            }
            if (st is YARG.Core.Engine.Keys.KeysStats ks && ks.IsFullCombo != isFc)
            {
                allModesValid = false;
                break;
            }
        }
        var nonFcKeys = OnlineRemoteStatsFactory.CreateStatsForSeat(new FinalSeatScoreSummary
        {
            GameMode = GameMode.ProKeys,
            Instrument = Instrument.ProKeys,
            NotesHit = 150,
            TotalNotes = 200,
            MaxCombo = 80,
            IsFc = false,
        }) as YARG.Core.Engine.Keys.KeysStats;
        var unsupportedStats = OnlineRemoteStatsFactory.CreateStatsForSeat(new FinalSeatScoreSummary { GameMode = GameMode.Menu });
        Assert(allModesValid && nonFcKeys != null && !nonFcKeys.IsFullCombo && unsupportedStats == null,
            "OnlineRemoteStatsFactory produces exact mode-matched BaseStats (Guitar/Drums/Vocals/Keys) with accurate Vocals % & Keys FC");
    }

    // ------------------------------------------------------------------------
    // Suite 2: Real LiteNetLib UDP sockets over 127.0.0.1
    // ------------------------------------------------------------------------
    private static void TestRealUdpLoopback()
    {
        using var host = new OnlineHostController(new LiteNetTransport()) { EnableLanBeacon = false };
        using var badClient = new OnlineClientController(new LiteNetTransport());
        using var client1 = new OnlineClientController(new LiteNetTransport());
        using var client2 = new OnlineClientController(new LiteNetTransport());

        var initialBand = new NetworkBandSnapshotPacket
        {
            BandId = Guid.NewGuid(),
            BandName = "Loopback Legends",
            FounderDisplayName = "HostPlayer",
            CurrentEra = 2,
            TransportTier = 1,
            TotalFans = 1250,
            ArenaXp = 420,
            SessionProXp = 610,
            PassedGigIds = new List<string> { "era1_open_mic", "era1_headliner" },
        };

        // Bind port 0 -> OS picks clean free ephemeral UDP port
        Assert(host.StartHosting(0, "HostPlayer", "badge_real_virtuoso", initialBand, "TEST99"), "Host started real LiteNetLib UDP socket");
        int port = host.LocalPort;
        Assert(port > 0, $"Host bound ephemeral UDP port {port}");

        // Build 4,000-song library (112 chunks > 64-slot LiteNetLib window) for Host, 3,900 shared for Client 1, 3,800 shared + alt Wonderwall for Client 2
        var hostLib = new List<LibraryManifestEntry>(4000);
        var c1Lib = new List<LibraryManifestEntry>(3900);
        var c2Lib = new List<LibraryManifestEntry>(3801);

        uint wonderwallTitleHash = LibraryIntersectionEngine.ComputeFnv1a32("Wonderwall|Oasis");
        var wonderwallExactHash = MakeHash("wonderwall-exact-v1");
        var wonderwallAltHash = MakeHash("wonderwall-different-custom-v2");
        var sharedHitHash = MakeHash("shared-song-000");

        hostLib.Add(new LibraryManifestEntry(sharedHitHash, 0x01FF, LibraryIntersectionEngine.ComputeFnv1a32("Everlong|Foo Fighters"), 0xABCD1234));
        c1Lib.Add(new LibraryManifestEntry(sharedHitHash, 0x01FF, LibraryIntersectionEngine.ComputeFnv1a32("Everlong|Foo Fighters"), 0xABCD1234));
        c2Lib.Add(new LibraryManifestEntry(sharedHitHash, 0x01FF, LibraryIntersectionEngine.ComputeFnv1a32("Everlong|Foo Fighters"), 0xABCD1234));

        hostLib.Add(new LibraryManifestEntry(wonderwallExactHash, 0x01FF, wonderwallTitleHash, 0x11112222));
        c1Lib.Add(new LibraryManifestEntry(wonderwallExactHash, 0x01FF, wonderwallTitleHash, 0x11112222));
        c2Lib.Add(new LibraryManifestEntry(wonderwallAltHash, 0x01FF, wonderwallTitleHash, 0x99998888));

        for (int i = 2; i < 4000; i++)
        {
            var h = MakeHash($"track-{i}");
            uint th = LibraryIntersectionEngine.ComputeFnv1a32($"Song {i}|Band {i}");
            var entry = new LibraryManifestEntry(h, 0x00FF, th);
            hostLib.Add(entry);
            if (i < 3900) c1Lib.Add(entry);
            if (i < 3800) c2Lib.Add(entry);
        }

        host.SetHostSeats(new List<NetSeatDescriptor>
        {
            new() { DisplayName = "HostPlayer", GameMode = GameMode.ProGuitar, Instrument = Instrument.ProGuitar_22Fret, Difficulty = Difficulty.Expert, IsReady = true },
        });
        host.SetHostLibrary(hostLib);

        // Wrong-PIN client must be rejected cleanly
        NetDisconnectReason? rejectedReason = null;
        badClient.OnDisconnectedFromHost += (r, _, _) => rejectedReason = r;
        badClient.Connect("127.0.0.1", port, "WRONG1", "Intruder", "", new List<NetSeatDescriptor>(), new List<LibraryManifestEntry>());

        // Two valid clients
        client1.Connect("127.0.0.1", port, "TEST99", "Alice", "badge_fc",
            new List<NetSeatDescriptor> { new() { DisplayName = "Alice", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretGuitar, Difficulty = Difficulty.Expert, IsReady = true } },
            c1Lib);
        client2.Connect("127.0.0.1", port, "TEST99", "Bob", "",
            new List<NetSeatDescriptor> { new() { DisplayName = "Bob", GameMode = GameMode.FourLaneDrums, Instrument = Instrument.ProDrums, Difficulty = Difficulty.Hard, IsReady = true } },
            c2Lib);

        bool PumpUntil(Func<bool> predicate, int timeoutMs = 4000)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                host.Tick();
                badClient.Tick();
                client1.Tick();
                client2.Tick();
                if (predicate()) return true;
                Thread.Sleep(5);
            }

            return predicate();
        }

        Assert(PumpUntil(() => rejectedReason == NetDisconnectReason.RejectedPinOrVersion), "Wrong PIN rejected cleanly over real UDP");
        Assert(PumpUntil(() => client1.IsConnected && client2.IsConnected && host.ConnectedPeerCount == 3), "Host + 2 Clients connected over 127.0.0.1 UDP");

        // Critical #4: Prove BulkReliable paces 4,000-song upload without head-of-line blocking ControlReliable!
        bool bulkPacingActive = client1.PendingBulkChunksToSend > 0 || client2.PendingBulkChunksToSend > 0;
        int controlWhileBulkCount = 0;
        bool controlArrivedDuringBulk = false;
        client1.OnNoticeReceived += (msg, _) =>
        {
            if (msg == "CONTROL_PROBE")
            {
                controlWhileBulkCount++;
                if (client1.PendingBulkChunksToSend > 0)
                {
                    controlArrivedDuringBulk = true;
                }
            }
        };
        host.BroadcastNotice("CONTROL_PROBE", isWarning: false);
        Assert(PumpUntil(() => controlWhileBulkCount == 1, 1000) && bulkPacingActive && controlArrivedDuringBulk,
            $"ControlReliable arrived immediately while BulkReliable was mid-upload ({client1.PendingBulkChunksToSend} chunks remaining)");

        Assert(PumpUntil(() =>
            client1.HostBandSnapshot?.BandName == "Loopback Legends" &&
            client2.HostBandSnapshot?.TotalFans == 1250 &&
            client1.ClockSync.HasSync && client2.ClockSync.HasSync),
            "Band Snapshot replicated and NTP ClockSync converged over real UDP");

        Assert(Math.Abs(client1.ClockSync.OffsetMs) < 50.0, $"Real loopback clock offset tight ({client1.ClockSync.OffsetMs:0.0} ms)");

        // Verify 4,000-song chunked library intersection completed over BulkReliable UDP without drops
        Assert(PumpUntil(() =>
            host.LibraryIntersection.EvaluateHostSong(sharedHitHash).AllPeersHaveSong &&
            client1.PendingBulkChunksToSend == 0 &&
            client2.PendingBulkChunksToSend == 0 &&
            client1.EvaluateSongOwnership(sharedHitHash).HaveExactCount == 3 &&
            client2.EvaluateSongOwnership(sharedHitHash).HaveExactCount == 3, 8000),
            "4,000-song paced BulkReliable library intersection synced [3/3] across Host + 2 UDP clients");

        var wwStatus = host.LibraryIntersection.EvaluateHostSong(wonderwallExactHash);
        Assert(wwStatus.HaveExactCount == 2 && wwStatus.AlternateChartCount == 1 && wwStatus.FormatShortBadge() == "[2/3 EXACT • 1 DIFF CHART]",
            $"Alternate-chart detection verified over UDP: {wwStatus.FormatShortBadge()}");

        // Select song with -4 st Runtime Transpose
        host.SelectLobbySong(sharedHitHash, "Everlong", "Foo Fighters", 1.0f, -4, 0, isTourGigSong: true);
        Assert(PumpUntil(() =>
            client1.CurrentSongState?.TransposeSemitones == -4 &&
            client2.CurrentSongState?.TransposeSemitones == -4),
            "SongTransposeSemitones (-4 st) replicated to both UDP clients");

        // Two-stage AllPeersReady barrier (Host TuningInstrument holds song until Host finishes tuning!)
        bool c1Loaded = false, c2Loaded = false;
        long c1StartLocal = 0, c2StartLocal = 0;
        bool hostStarted = false;
        client1.OnLoadSongCommandReceived += _ => c1Loaded = true;
        client2.OnLoadSongCommandReceived += _ => c2Loaded = true;
        client1.OnSongStartScheduled += (_, t) => c1StartLocal = t;
        client2.OnSongStartScheduled += (_, t) => c2StartLocal = t;
        host.OnAuthoritativeSongStart += _ => hostStarted = true;

        host.BeginLoadingSong(forceNoSafetyNet: false, rowdyCrowd: false, vocalChartSelection: 0);
        Assert(PumpUntil(() => c1Loaded && c2Loaded), "LoadSongCommand delivered to both UDP clients");

        // Host enters RealGuitarTuner; Clients finish loading early
        host.SetHostLoadPhase(OnlinePeerLoadPhase.TuningInstrument);
        var c1SeatId = client1.GetAssignedLocalSeats()[0].SeatId;
        var c2SeatId = client2.GetAssignedLocalSeats()[0].SeatId;
        var hostSeatId = host.GetAllSeatsSnapshot().First(s => s.OwnerPeerId == NetPeerId.Host.Value).SeatId;

        client1.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo>
        {
            new() { SeatId = c1SeatId, StarThresholds = new[] { 10000, 20000, 40000, 60000, 90000, 120000 }, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons },
        });
        client2.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo>
        {
            new() { SeatId = c2SeatId, StarThresholds = new[] { 10000, 20000, 40000, 60000, 90000, 120000 }, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons },
        });

        PumpUntil(() => false, 100);
        Assert(!hostStarted && c1StartLocal == 0, "RealGuitarTuner barrier held SongStart while Host was TuningInstrument");

        // Host finishes tuning -> SongStart releases immediately with combined 3-seat star thresholds
        host.SetHostLoadPhase(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo>
        {
            new() { SeatId = hostSeatId, StarThresholds = new[] { 10000, 20000, 40000, 60000, 90000, 120000 }, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons },
        });
        Assert(PumpUntil(() => hostStarted && c1StartLocal > 0 && c2StartLocal > 0), "AllPeersReady released SongStart to all 3 UDP peers");
        Assert(host.AuthoritativeBandStarThresholds[4] > 270000,
            $"Full-band 5-star threshold combined all 3 seats ({host.AuthoritativeBandStarThresholds[4]:N0})");

        // Stream 20 Hz telemetry across UDP and confirm BandScore sums all 3 seats
        client1.SendLocalTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = c1SeatId, SongInputTimeMs = 5000, PersonalScore = 24000, HappinessByte = 240, Multiplier = 4 } });
        client2.SendLocalTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = c2SeatId, SongInputTimeMs = 5000, PersonalScore = 18000, HappinessByte = 220, Multiplier = 4 } });
        PumpUntil(() => host.LiveSeatTelemetry.Count >= 2, 1000);
        host.SubmitHostTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = hostSeatId, SongInputTimeMs = 5000, PersonalScore = 31000, HappinessByte = 250, Multiplier = 4 } });

        Assert(PumpUntil(() =>
            client1.LatestBandTelemetry?.AuthoritativeBandScore == 73000 &&
            client2.LatestBandTelemetry?.AuthoritativeBandScore == 73000),
            "Live 20 Hz UDP telemetry aggregated exact BandScore (73,000) across all 3 peers");
    }

    // ------------------------------------------------------------------------
    // Suite 3: 4-Peer Simulated Chaos (85ms RTT, +-25ms Jitter, 5% Loss, Stagger, Unison, Fail/Revive, Disconnect)
    // ------------------------------------------------------------------------
    private static void TestFourPeerChaosSimulation()
    {
        var hub = new SimulatedNetworkHub(seed: 20261228);
        hub.DefaultCondition.OneWayLatencyMs = 42.5; // 85ms RTT
        hub.DefaultCondition.JitterMs = 25.0;        // +-25ms jitter
        hub.DefaultCondition.PacketLossRate = 0.05;  // 5% packet loss
        hub.DefaultCondition.MaxDatagramBytes = 1280;
        hub.DefaultCondition.EnforceMtuOnUnreliable = true;

        var hostNode = hub.CreateNode("Host", initialClockOffsetMs: 5000);
        var c1Node = hub.CreateNode("Client1", initialClockOffsetMs: 3600); // -1400ms clock skew
        var c2Node = hub.CreateNode("Client2", initialClockOffsetMs: 8200); // +3200ms clock skew
        var c3Node = hub.CreateNode("Client3", initialClockOffsetMs: 5900); // +900ms clock skew

        using var host = new OnlineHostController(hostNode) { EnableLanBeacon = false };
        using var c1 = new OnlineClientController(c1Node);
        using var c2 = new OnlineClientController(c2Node);
        using var c3 = new OnlineClientController(c3Node);

        void StepSim(int totalMs, int stepMs = 10)
        {
            for (int t = 0; t < totalMs; t += stepMs)
            {
                hub.Advance(stepMs);
                host.Tick();
                c1.Tick();
                c2.Tick();
                c3.Tick();
            }
        }

        var songHash = MakeHash("chaos-anthem");
        var lib = new List<LibraryManifestEntry> { new(songHash, 0x01FF, 0xCAFEBABE, 0x12345678) };

        host.StartHosting(27777, "HostGuy", "badge_rg", new NetworkBandSnapshotPacket { BandName = "Chaos Quartet", CurrentEra = 3 }, "CHAOS1");
        // Host dual-wielding Real Guitar + Vocals (2 seats on 1 PC!)
        host.SetHostSeats(new List<NetSeatDescriptor>
        {
            new() { DisplayName = "HostGuy", GameMode = GameMode.ProGuitar, Instrument = Instrument.ProGuitar_22Fret, Difficulty = Difficulty.Expert, IsReady = true },
            new() { DisplayName = "HostGuy (Vox)", GameMode = GameMode.Vocals, Instrument = Instrument.Vocals, Difficulty = Difficulty.Expert, IsReady = true },
        });
        host.SetHostLibrary(lib);

        c1.Connect("sim-host", 27777, "CHAOS1", "Alex", "", new List<NetSeatDescriptor> { new() { DisplayName = "Alex", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretGuitar, Difficulty = Difficulty.Expert, IsReady = true } }, lib);
        c2.Connect("sim-host", 27777, "CHAOS1", "Sam", "", new List<NetSeatDescriptor> { new() { DisplayName = "Sam", GameMode = GameMode.FourLaneDrums, Instrument = Instrument.ProDrums, Difficulty = Difficulty.Expert, IsReady = true } }, lib);
        c3.Connect("sim-host", 27777, "CHAOS1", "Jordan", "", new List<NetSeatDescriptor> { new() { DisplayName = "Jordan", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretBass, Difficulty = Difficulty.Hard, IsReady = true } }, lib);

        // Run 8 seconds of lobby clock sync pings under 85ms RTT + +-25ms jitter + 5% loss
        StepSim(8000, 20);
        Assert(host.ConnectedPeerCount == 4 && host.GetAllSeatsSnapshot().Count == 5, "4 peers / 5 seats connected under chaos network");
        Assert(Math.Abs(c1.ClockSync.OffsetMs - 1400.0) <= 18.0, $"Client1 NTP clock converged despite -1400ms skew & jitter (est={c1.ClockSync.OffsetMs:0.0}ms)");
        Assert(Math.Abs(c2.ClockSync.OffsetMs - (-3200.0)) <= 18.0, $"Client2 NTP clock converged despite +3200ms skew & jitter (est={c2.ClockSync.OffsetMs:0.0}ms)");

        // Configure Phase C Day-1 Performer-Lead Timeline Stagger (+50ms recipient offset on clients)
        host.SetPlannedPeerTimelineOffsetMs(NetPeerId.Host.Value, 0);
        host.SetPlannedPeerTimelineOffsetMs(c1.AssignedPeerId, 50);
        host.SetPlannedPeerTimelineOffsetMs(c2.AssignedPeerId, 50);
        host.SetPlannedPeerTimelineOffsetMs(c3.AssignedPeerId, 50);

        host.SelectLobbySong(songHash, "Chaos Anthem", "The Packets", 1.0f, -2, noFailMode: 0, isTourGigSong: true);
        host.BeginLoadingSong(forceNoSafetyNet: true, rowdyCrowd: true, vocalChartSelection: 0, activeGigId: "wager_underground");
        StepSim(400);

        var hostSeats = host.GetAllSeatsSnapshot().Where(s => s.OwnerPeerId == NetPeerId.Host.Value).ToList();
        byte hostRgSeat = hostSeats[0].SeatId;
        byte hostVoxSeat = hostSeats[1].SeatId;
        byte c1Seat = c1.GetAssignedLocalSeats()[0].SeatId;
        byte c2Seat = c2.GetAssignedLocalSeats()[0].SeatId;
        byte c3Seat = c3.GetAssignedLocalSeats()[0].SeatId;

        var unisonTicks = new List<uint> { 9600, 19200 };
        int[] baseThresh = { 10000, 25000, 50000, 80000, 110000, 150000 };

        long c1ScheduledStart = 0;
        c1.OnSongStartScheduled += (_, localMs) => c1ScheduledStart = localMs;

        host.SetHostLoadPhase(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo>
        {
            new() { SeatId = hostRgSeat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons, UnisonPhraseStartTicks = unisonTicks },
            new() { SeatId = hostVoxSeat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasStarPower },
        });
        c1.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo> { new() { SeatId = c1Seat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons, UnisonPhraseStartTicks = unisonTicks } });
        c2.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo> { new() { SeatId = c2Seat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons, UnisonPhraseStartTicks = unisonTicks } });
        c3.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo> { new() { SeatId = c3Seat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasUnisons, UnisonPhraseStartTicks = unisonTicks } });

        StepSim(600);
        Assert(host.Phase == OnlineLobbyPhase.InGameplay && host.ActiveSongStart != null && c1ScheduledStart > 0,
            "All 4 peers released synchronized SongStart under packet loss");
        Assert(host.ActiveSongStart!.GetOffsetForPeer(c1.AssignedPeerId) == 50,
            "Day-1 Phase C PeerTimelineOffsetMs (+50ms) delivered to staggered recipients");

        // Test Unison Phrase completion across 85ms RTT + 50ms stagger!
        int unisonAwardsOnC1 = 0;
        int reviveBroadcastsOnC2 = 0;
        int pauseCountOnHost = 0;
        c1.OnCriticalEventReceived += e => { if (e.Kind == BandCriticalEventKind.UnisonAwarded) unisonAwardsOnC1++; };
        c2.OnCriticalEventReceived += e => { if (e.Kind == BandCriticalEventKind.BandReviveBroadcast) reviveBroadcastsOnC2++; };
        host.OnPauseStateChanged += p => { if (p.Action == PauseActionKind.Pause) pauseCountOnHost++; };

        host.SubmitHostCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.UnisonPhraseHit, SeatId = hostRgSeat, SongInputTime = 20.0, ParamInt = 9600 });
        c1.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.UnisonPhraseHit, SeatId = c1Seat, SongInputTime = 20.02, ParamInt = 9600 });
        c2.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.UnisonPhraseHit, SeatId = c2Seat, SongInputTime = 20.04, ParamInt = 9600 });
        c3.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.UnisonPhraseHit, SeatId = c3Seat, SongInputTime = 20.05, ParamInt = 9600 });
        StepSim(500);
        Assert(host.UnisonTracker.AwardedCount == 1 && unisonAwardsOnC1 == 1,
            "4-seat Unison phrase awarded cleanly across 85ms RTT + 50ms timeline stagger + 5% loss");

        // Test PlayerFailed + Band Happiness Drain + Remote Star Power Rescue!
        c2.SendLocalTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = c2Seat, SongInputTimeMs = 30000, PersonalScore = 20000, HappinessByte = 0, Flags = TelemetryFlags.IsFailed } });
        c2.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.PlayerFailed, SeatId = c2Seat, SongInputTime = 30.0 });
        c1.SendLocalTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = c1Seat, SongInputTimeMs = 30000, PersonalScore = 25000, HappinessByte = 220 } });
        c3.SendLocalTelemetry(new[] { new SeatTelemetrySnapshot { SeatId = c3Seat, SongInputTimeMs = 30000, PersonalScore = 22000, HappinessByte = 210 } });
        StepSim(300);
        host.SubmitHostTelemetry(new[]
        {
            new SeatTelemetrySnapshot { SeatId = hostRgSeat, SongInputTimeMs = 30000, PersonalScore = 30000, HappinessByte = 240 },
            new SeatTelemetrySnapshot { SeatId = hostVoxSeat, SongInputTimeMs = 30000, PersonalScore = 15000, HappinessByte = 230 },
        });

        // Client 1 activates Star Power -> Host automatically triggers BandReviveBroadcast!
        c1.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.StarPowerToggle, SeatId = c1Seat, SongInputTime = 31.0, ParamInt = 1 });
        StepSim(500);
        Assert(reviveBroadcastsOnC2 == 1 && (host.LiveSeatTelemetry[c2Seat].Flags & TelemetryFlags.IsFailed) == 0,
            "Remote Star Power activation triggered authoritative BandReviveBroadcast & cleared failed flag");

        // Test Client Pause Cooldown (1st succeeds, immediate 2nd within 15s ignored + cooldown notice) + Synchronized HostResumeSong!
        int cooldownNoticeOnC1 = 0;
        long resumeAtServerMsOnC1 = 0;
        c1.OnNoticeReceived += (msg, warn) => { if (warn && msg.Contains("cooldown", StringComparison.OrdinalIgnoreCase)) cooldownNoticeOnC1++; };
        c1.OnPauseStateReceived += p => { if (p.Action == PauseActionKind.ResumeCountdown) resumeAtServerMsOnC1 = p.ResumeAtServerMonoMs; };

        c1.RequestBandPause(35.0);
        StepSim(300);
        c1.RequestBandPause(35.5);
        StepSim(300);
        Assert(pauseCountOnHost == 1 && cooldownNoticeOnC1 == 1,
            "Client pause cooldown enforced (1 pause accepted, rapid spam blocked with cooldown notice)");

        long hostBeforeResumeMs = host.MonotonicTimeMs;
        host.HostResumeSong(35.0);
        StepSim(300);
        Assert(resumeAtServerMsOnC1 >= hostBeforeResumeMs + 200,
            $"HostResumeSong scheduled synchronized future ResumeAtServerMonoMs (+{resumeAtServerMsOnC1 - hostBeforeResumeMs} ms)");

        // Test Mid-Song Client #3 Abrupt Disconnect -> Remaining 3 peers finish song cleanly!
        c3Node.ForceSimulateDrop(NetDisconnectReason.Timeout);
        StepSim(400);
        Assert(host.ConnectedPeerCount == 3 && !host.LiveSeatTelemetry.ContainsKey(c3Seat),
            "Mid-song Client #3 disconnect cleaned up remote seat without breaking Band");

        // Remaining 3 peers submit completion -> authoritative SongOutcomePacket delivered!
        SongOutcomePacket? c1Outcome = null;
        SongOutcomePacket? c2Outcome = null;
        c1.OnSongOutcomeReceived += o => c1Outcome = o;
        c2.OnSongOutcomeReceived += o => c2Outcome = o;

        host.SubmitHostSongCompletion(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = hostRgSeat, OwnerPeerId = 1, DisplayName = "HostGuy", GameMode = GameMode.ProGuitar, Instrument = Instrument.ProGuitar_22Fret, Difficulty = Difficulty.Expert, PersonalScore = 140000, Stars = 5, Percent = 0.98f, NotesHit = 490, TotalNotes = 500, MaxCombo = 300, IsFc = false, IsScoreValid = true },
            new() { SeatId = hostVoxSeat, OwnerPeerId = 1, DisplayName = "HostGuy (Vox)", GameMode = GameMode.Vocals, Instrument = Instrument.Vocals, Difficulty = Difficulty.Expert, PersonalScore = 60000, Stars = 5, Percent = 0.97f, NotesHit = 38, TotalNotes = 40, MaxCombo = 30, IsFc = false, IsScoreValid = true },
        });
        c1.SendSongCompletionReport(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = c1Seat, OwnerPeerId = c1.AssignedPeerId, DisplayName = "Alex", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretGuitar, Difficulty = Difficulty.Expert, PersonalScore = 135000, BandBonusScore = 12000, Stars = 5, Percent = 1.0f, NotesHit = 600, TotalNotes = 600, MaxCombo = 600, IsFc = true, IsScoreValid = true, StarPowerRevives = 1 },
        });
        c2.SendSongCompletionReport(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = c2Seat, OwnerPeerId = c2.AssignedPeerId, DisplayName = "Sam", GameMode = GameMode.FourLaneDrums, Instrument = Instrument.ProDrums, Difficulty = Difficulty.Expert, PersonalScore = 120000, BandBonusScore = 10000, Stars = 5, Percent = 0.96f, NotesHit = 720, TotalNotes = 750, MaxCombo = 280, IsFc = false, IsScoreValid = true },
        });

        StepSim(800);
        Assert(c1Outcome != null && c2Outcome != null && c1Outcome.BandScore == 477000 && c1Outcome.BandRevives == 1 && c1Outcome.UnisonPhrasesHit == 1,
            $"Authoritative SongOutcomePacket delivered after mid-song drop (BandScore={c1Outcome?.BandScore:N0}, Revives={c1Outcome?.BandRevives}, Unisons={c1Outcome?.UnisonPhrasesHit})");

        // Critical #3 + Major #3/#4: Start Song #2 with NoFail=1, RowdyCrowd=true, VocalChartSelection=2
        // Prove: (a) NoFail blocks bogus PlayerFailed / BandReviveBroadcast, (b) RowdyCrowd & VocalChartSelection sync to Guests,
        // and (c) 4.0s Host completion deadline synthesizes stalled Client #2!
        int song2HostOutcomeCount = 0;
        int song2RevivesOnC2 = 0;
        SongOutcomePacket? song2C1Outcome = null;
        host.OnAllPeersSongCompleted += _ => song2HostOutcomeCount++;
        c1.OnSongOutcomeReceived += o => song2C1Outcome = o;
        c2.OnCriticalEventReceived += e => { if (e.Kind == BandCriticalEventKind.BandReviveBroadcast) song2RevivesOnC2++; };

        host.SelectLobbySong(songHash, "Chaos Encore", "The Packets", 1.0f, 0, noFailMode: 1, isTourGigSong: false);
        host.BeginLoadingSong(forceNoSafetyNet: false, rowdyCrowd: true, vocalChartSelection: 2);
        StepSim(400);
        Assert(c1.ActiveRunCommand != null && c1.ActiveRunCommand.RowdyCrowd && c1.ActiveRunCommand.VocalChartSelection == 2 && c1.ActiveRunCommand.NoFailMode == 1,
            "Major #4: LoadSongCommand replicated RowdyCrowd=true, VocalChartSelection=2, and NoFailMode=1 to Guests");

        host.SetHostLoadPhase(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo>
        {
            new() { SeatId = hostRgSeat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasStarPower },
            new() { SeatId = hostVoxSeat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasStarPower },
        });
        c1.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo> { new() { SeatId = c1Seat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasStarPower } });
        c2.ReportLoadState(OnlinePeerLoadPhase.ReadyToStart, new List<SeatLoadStarInfo> { new() { SeatId = c2Seat, StarThresholds = baseThresh, StarPowerPresence = EngineManager.EngineContainer.ChartStarPowerPresence.HasStarPower } });
        StepSim(600);

        // Major #3: Under NoFail=1, a bogus PlayerFailed + SP toggle must NOT trigger a fake BandReviveBroadcast!
        c2.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.PlayerFailed, SeatId = c2Seat, SongInputTime = 15.0 });
        c1.SendCriticalEvent(new BandCriticalEventPacket { Kind = BandCriticalEventKind.StarPowerToggle, SeatId = c1Seat, SongInputTime = 15.5, ParamInt = 1 });
        StepSim(300);
        Assert(song2RevivesOnC2 == 0, "Major #3: NoFail mode suppressed false PlayerFailed & bogus BandReviveBroadcast");

        // Client #2 streams live telemetry (88,000 pts, 450/500 notes -> 90%, 4 stars), then stalls at song end!
        c2.SendLocalTelemetry(new[]
        {
            new SeatTelemetrySnapshot
            {
                SeatId = c2Seat,
                SongInputTimeMs = 120000,
                PersonalScore = 88000,
                PersonalBandBonusScore = 4000,
                Combo = 140,
                Multiplier = 4,
                HappinessByte = 220,
                NotesHit = 450,
                NotesTotalSeen = 500,
                Flags = TelemetryFlags.ScoreValid,
            },
        });
        StepSim(250);

        // Host and Client #1 submit completion; Client #2 stays connected and NEVER sends SongCompletionReport!
        host.SubmitHostSongCompletion(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = hostRgSeat, OwnerPeerId = 1, DisplayName = "HostGuy", GameMode = GameMode.ProGuitar, Instrument = Instrument.ProGuitar_22Fret, Difficulty = Difficulty.Expert, PersonalScore = 100000, Stars = 4, Percent = 0.95f, NotesHit = 475, TotalNotes = 500, MaxCombo = 200, IsFc = false, IsScoreValid = true },
            new() { SeatId = hostVoxSeat, OwnerPeerId = 1, DisplayName = "HostGuy (Vox)", GameMode = GameMode.Vocals, Instrument = Instrument.Vocals, Difficulty = Difficulty.Expert, PersonalScore = 50000, Stars = 3, Percent = 0.92f, NotesHit = 37, TotalNotes = 40, MaxCombo = 25, IsFc = false, IsScoreValid = true },
        });
        c1.SendSongCompletionReport(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = c1Seat, OwnerPeerId = c1.AssignedPeerId, DisplayName = "Alex", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretGuitar, Difficulty = Difficulty.Expert, PersonalScore = 110000, Stars = 5, Percent = 0.99f, NotesHit = 594, TotalNotes = 600, MaxCombo = 320, IsFc = false, IsScoreValid = true },
        });

        // Must NOT finalize yet at 2.0s (still waiting within 4.0s window)
        StepSim(2000);
        Assert(song2HostOutcomeCount == 0 && song2C1Outcome == null,
            "Host holds SongOutcome before 4.0s deadline while waiting for lagging peer");

        // Advance past 4.0s deadline -> Host synthesizes Client #2 from live telemetry & broadcasts!
        StepSim(2500);
        var synthC2 = song2C1Outcome?.AllSeatResults.FirstOrDefault(s => s.SeatId == c2Seat);
        Assert(song2HostOutcomeCount == 1 &&
               song2C1Outcome != null &&
               synthC2 != null &&
               synthC2.PersonalScore == 88000 &&
               synthC2.BandBonusScore == 4000 &&
               synthC2.Stars == 4 &&
               Math.Abs(synthC2.Percent - 0.90f) < 0.01f &&
               song2C1Outcome.BandScore == (100000 + 50000 + 110000 + 88000 + 4000),
            $"Host 4.0s completion deadline synthesized stalled peer from telemetry (BandScore={song2C1Outcome?.BandScore:N0}, C2={synthC2?.PersonalScore:N0}/{synthC2?.Stars}*)");

        // Late SongCompletionReport arriving after deadline must NOT double-finalize!
        c2.SendSongCompletionReport(new List<FinalSeatScoreSummary>
        {
            new() { SeatId = c2Seat, OwnerPeerId = c2.AssignedPeerId, DisplayName = "Sam", GameMode = GameMode.FourLaneDrums, Instrument = Instrument.ProDrums, Difficulty = Difficulty.Expert, PersonalScore = 90000, Stars = 4, Percent = 0.91f, NotesHit = 455, TotalNotes = 500, MaxCombo = 150, IsFc = false, IsScoreValid = true },
        });
        StepSim(400);
        Assert(song2HostOutcomeCount == 1, "Late SongCompletionReport after deadline is ignored (zero double-settlement)");

        Assert(hub.MtuViolationCount == 0 && hub.DroppedPacketsCount > 0,
            $"Zero Tailscale 1280B MTU violations while surviving {hub.DroppedPacketsCount} simulated dropped packets");
    }

    // ------------------------------------------------------------------------
    // Suite 4: 4-Machine Ephemeral SQLite Band/Account Isolation & Wager Audit
    // ------------------------------------------------------------------------
    private static void TestSqliteBandAccountIsolationAndWagers(string worktreeRoot)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"fretshift-online-sql-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string achPath = Path.Combine(worktreeRoot, "Assets", "StreamingAssets", "achievements.json");
            string toursDir = Path.Combine(worktreeRoot, "Assets", "StreamingAssets", "tours");
            var achEngine = AchievementEngine.LoadFromFileOrDefault(achPath);
            var tourCatalog = TourCatalog.LoadFromDirectoriesOrDefault(toursDir, null, null);
            var wagerGig = tourCatalog.Gigs.First(g => g.Id == "wager_underground"); // $1,000 buy-in -> $2,500 bonus, 800 fans, 1 token

            using var hostDb = new AccountDatabase(Path.Combine(tempDir, "host.db"));
            using var c1Db = new AccountDatabase(Path.Combine(tempDir, "c1.db"));
            using var c2Db = new AccountDatabase(Path.Combine(tempDir, "c2.db"));
            using var c3Db = new AccountDatabase(Path.Combine(tempDir, "c3.db"));

            var hostAcc = hostDb.CreateAccount("HostTyler");
            var hostBand = hostDb.CreateBand("FretShift Originals");
            hostDb.EnsureBandMember(hostBand.Id, hostAcc.Id, "Founder");
            hostDb.TryApplyCurrencyDelta(hostAcc.Id, 2000, "Seed", "", "Seed", out _);

            var c1Acc = c1Db.CreateAccount("GuestAlex");
            c1Db.TryApplyCurrencyDelta(c1Acc.Id, 2000, "Seed", "", "Seed", out _);

            var c2Acc = c2Db.CreateAccount("GuestSam");
            c2Db.TryApplyCurrencyDelta(c2Acc.Id, 500, "Seed", "", "Seed", out _);

            var c3Acc = c3Db.CreateAccount("GuestJordan");
            c3Db.TryApplyCurrencyDelta(c3Acc.Id, 2000, "Seed", "", "Seed", out _);

            // Escrow Host ($1,000), Client 1 Match Buy-In ($1,000), Client 3 Match Buy-In ($1,000)
            Assert(TourProgressionService.TryEscrowWagerBuyIn(hostDb, hostAcc.Id, wagerGig, out _), "Host escrowed $1,000 wager buy-in");
            Assert(TourProgressionService.TryEscrowWagerBuyIn(c1Db, c1Acc.Id, wagerGig, out _), "Client 1 escrowed optional Match Buy-In ($1,000)");
            Assert(TourProgressionService.TryEscrowWagerBuyIn(c3Db, c3Acc.Id, wagerGig, out _), "Client 3 escrowed optional Match Buy-In ($1,000)");

            // Verify Client 3 Host-Disconnect WagerRefund does NOT inflate LifetimeCurrencyEarned!
            long c3LifetimeBeforeRefund = c3Db.GetAccount(c3Acc.Id)!.LifetimeCurrencyEarned;
            Assert(OnlineProgressionSettlement.RefundGuestWagerEscrow(c3Db, c3Acc.Id, wagerGig.Id, wagerGig.Name, wagerGig.WagerBuyIn, "HostDisconnected"),
                "Client 3 received faultless WagerRefund on simulated Host disconnect");
            var c3After = c3Db.GetAccount(c3Acc.Id)!;
            Assert(c3After.CurrencyBalance == 2000 && c3After.LifetimeCurrencyEarned == c3LifetimeBeforeRefund,
                $"WagerRefund restored exact $2,000 balance with ZERO LifetimeCurrencyEarned inflation ({c3After.LifetimeCurrencyEarned})");

            // Simulate 3-song Wager Gig completion between Host, Client 1 (Matched Buy-In), and Client 2 (Risk-Free Session Cut)
            var outcomes = new List<TourGigSongOutcome>();
            for (int songIdx = 0; songIdx < 3; songIdx++)
            {
                var songOutcome = new SongOutcomePacket
                {
                    RunId = Guid.NewGuid(),
                    SongHash = MakeHash($"wager-song-{songIdx}"),
                    SongName = $"Wager Track {songIdx + 1}",
                    HumanBandSize = 3,
                    BandScore = 390000,
                    BandStars = 5,
                    AllHumansFc = false,
                    BandRevives = songIdx == 1 ? 1 : 0,
                    SetlistSongsCompleted = songIdx + 1,
                    AllSeatResults = new List<FinalSeatScoreSummary>
                    {
                        new() { SeatId = 1, OwnerPeerId = 1, DisplayName = "HostTyler", GameMode = GameMode.ProGuitar, Instrument = Instrument.ProGuitar_22Fret, Difficulty = Difficulty.Expert, PersonalScore = 140000, Stars = 5, Percent = 0.97f, NotesHit = 485, TotalNotes = 500, MaxCombo = 310, IsFc = false, IsScoreValid = true },
                        new() { SeatId = 2, OwnerPeerId = 2, DisplayName = "GuestAlex", GameMode = GameMode.FiveFretGuitar, Instrument = Instrument.FiveFretGuitar, Difficulty = Difficulty.Expert, PersonalScore = 135000, Stars = 5, Percent = 0.99f, NotesHit = 594, TotalNotes = 600, MaxCombo = 420, IsFc = false, IsScoreValid = true },
                        new() { SeatId = 3, OwnerPeerId = 3, DisplayName = "GuestSam", GameMode = GameMode.FourLaneDrums, Instrument = Instrument.ProDrums, Difficulty = Difficulty.Hard, PersonalScore = 115000, Stars = 5, Percent = 0.96f, NotesHit = 672, TotalNotes = 700, MaxCombo = 250, IsFc = false, IsScoreValid = true },
                    },
                };

                OnlineProgressionSettlement.SettleHostOnlineSong(
                    hostDb, achEngine, hostBand.Id, songOutcome,
                    new Dictionary<byte, Guid> { [1] = hostAcc.Id }, 1.0f, out var bandRes);
                Assert(bandRes != null && bandRes.FansEarned > 0 && bandRes.SessionProXpEarned > 0 && bandRes.ArenaXpEarned > 0,
                    $"Song {songIdx + 1}: Host Band earned Fans (+{bandRes?.FansEarned}), ArenaXP (+{bandRes?.ArenaXpEarned}), SessionProXP (+{bandRes?.SessionProXpEarned})");

                var c1Rewards = OnlineProgressionSettlement.SettleClientOnlineSong(
                    c1Db, achEngine, songOutcome, new Dictionary<byte, Guid> { [2] = c1Acc.Id }, 1.0f);
                var c2Rewards = OnlineProgressionSettlement.SettleClientOnlineSong(
                    c2Db, achEngine, songOutcome, new Dictionary<byte, Guid> { [3] = c2Acc.Id }, 1.0f);
                Assert(c1Rewards.Count == 1 && c1Rewards[0].SongCurrencyEarned > 0 && c2Rewards.Count == 1 && c2Rewards[0].SongCurrencyEarned > 0,
                    $"Song {songIdx + 1}: Clients earned localized co-op song cash (Alex=${c1Rewards[0].SongCurrencyEarned}, Sam=${c2Rewards[0].SongCurrencyEarned})");

                outcomes.Add(new TourGigSongOutcome { BandStars = 5, AverageHumanPercent = 0.973f, Failed = false });
            }

            // Settle Final Wager Gig on Host -> broadcast TourGigResultPacket -> Settle locally on Clients
            var hostGigResult = TourProgressionService.CompleteGig(
                hostDb, achEngine, hostBand.Id, wagerGig, outcomes, new[] { hostAcc.Id });
            var updatedHostBand = hostDb.GetBand(hostBand.Id)!;
            var gigPkt = OnlineProgressionSettlement.BuildTourGigResultPacket(wagerGig, hostGigResult, aborted: false, updatedHostBand.TransportTier);

            long c1GigCash = OnlineProgressionSettlement.SettleClientTourGigResult(c1Db, achEngine, gigPkt, new[] { c1Acc.Id }, clientOptedIntoWagerMatch: true);
            long c2GigCash = OnlineProgressionSettlement.SettleClientTourGigResult(c2Db, achEngine, gigPkt, new[] { c2Acc.Id }, clientOptedIntoWagerMatch: false);

            Assert(hostGigResult.Passed && updatedHostBand.TotalFans >= 800 && updatedHostBand.CurrentEra >= 2,
                $"Host Band cleared Wager Gig & advanced to Era {updatedHostBand.CurrentEra} ({updatedHostBand.TotalFans} Fans)");
            Assert(hostDb.GetBandMembers(hostBand.Id).Count == 1,
                "Host BandMembers contains ONLY Host account (0 remote foreign AccountIds polluted Host DB)");
            Assert(c1GigCash == 2500 && c1Db.GetAccount(c1Acc.Id)!.ForgeTokens == 1,
                $"Client 1 (Matched Buy-In) won full $2,500 + 1 Forge Token (Wallet=${c1Db.GetAccount(c1Acc.Id)!.CurrencyBalance:N0})");
            Assert(c2GigCash == 375 && c2Db.GetAccount(c2Acc.Id)!.ForgeTokens == 1,
                $"Client 2 (Risk-Free Session Cut) earned $375 + 1 Forge Token (Wallet=${c2Db.GetAccount(c2Acc.Id)!.CurrencyBalance:N0})");
            Assert(c1Db.GetAllBands().Count == 0 && c2Db.GetAllBands().Count == 0,
                "Client local accounts.db files contain ZERO foreign Band/Tour rows!");

            // Verify Host BandSnapshot replication reflects updated Era/Fans/PassedGigs
            var postSnap = OnlineProgressionSettlement.BuildBandSnapshot(hostDb, hostBand.Id, "HostTyler");
            Assert(postSnap.CurrentEra >= 2 && postSnap.PassedGigIds.Contains("wager_underground"),
                $"Updated NetworkBandSnapshot carries Era {postSnap.CurrentEra} and cleared gig 'wager_underground'");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
