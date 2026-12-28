using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YARG.Accounts;
using YARG.Core;
using YARG.Tour;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static void Assert(bool cond, string message)
    {
        if (cond)
        {
            _passed++;
        }
        else
        {
            _failed++;
            Console.Error.WriteLine($"FAIL: {message}");
        }
    }

    public static int Main()
    {
        string catalogPath = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets\achievements.json";
        Assert(File.Exists(catalogPath), $"Catalog exists at {catalogPath}");

        var engine = AchievementEngine.LoadFromFileOrDefault(catalogPath);
        Assert(engine.Definitions.Count == 41, $"Loaded 41 achievements (got {engine.Definitions.Count})");
        Assert(engine.Definitions.Select(d => d.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 41,
            "All 41 achievement IDs are unique");
        Assert(engine.Definitions.All(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Description) && d.RewardCurrency > 0),
            "All 41 achievements have name, description, and positive currency reward");

        string tempDb = Path.Combine(Path.GetTempPath(), $"yarg-accounts-test-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new AccountDatabase(tempDb);

            // 1. Account creation, renaming, and many-to-one instrument profile links
            var mainAcc = db.CreateAccount("Player 1");
            var friendAcc = db.CreateAccount("Guest Friend");
            Assert(db.RenameAccount(friendAcc.Id, "Sarah"), "Renamed account");
            Assert(db.GetAccount(friendAcc.Id)?.DisplayName == "Sarah", "Rename persisted");

            var guitarRig = Guid.NewGuid();
            var vocalsRig = Guid.NewGuid();
            var realGuitarRig = Guid.NewGuid();
            db.LinkProfileToAccount(guitarRig, mainAcc.Id);
            db.LinkProfileToAccount(vocalsRig, mainAcc.Id);
            db.LinkProfileToAccount(realGuitarRig, mainAcc.Id);
            Assert(db.GetLinkedProfileIds(mainAcc.Id).Count == 3, "3 instrument profiles linked to 1 Player Account");
            Assert(db.GetDefaultAccountIdForProfile(realGuitarRig) == mainAcc.Id, "Real Guitar profile resolves to main account");

            // 2. Dual-wielding run (Real Guitar + Vocals on same account simultaneously!)
            var dualRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_wonderwall",
                SongName = "Wonderwall",
                SongSpeed = 1.0f,
                BandScore = 350_000,
                BandStars = 6,
                HumanBandSize = 2,
                AllHumansFc = true,
                TotalUnisonPhrases = 3,
                UnisonPhrasesHit = 3,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        ProfileId = realGuitarRig,
                        ProfileName = "Real Guitar",
                        Instrument = Instrument.ProGuitar_22Fret,
                        GameMode = GameMode.ProGuitar,
                        Difficulty = Difficulty.Expert,
                        Score = 210_000,
                        Stars = 6,
                        Percent = 1.0f,
                        MaxCombo = 520,
                        IsFc = true,
                        TimeInStarPower = 52.0,
                        IsScoreValid = true,
                    },
                    new()
                    {
                        AccountId = mainAcc.Id,
                        ProfileId = vocalsRig,
                        ProfileName = "Vocals 1",
                        Instrument = Instrument.Vocals,
                        GameMode = GameMode.Vocals,
                        Difficulty = Difficulty.Expert,
                        Score = 140_000,
                        Stars = 6,
                        Percent = 1.0f,
                        MaxCombo = 60,
                        IsFc = true,
                        TimeInStarPower = 20.0,
                        IsScoreValid = true,
                    },
                },
            };

            var dualRewards = AccountProgressionService.ProcessSongCompletion(db, engine, dualRun);
            Assert(dualRewards.Count == 1, "Dual-wield credits 1 combined AccountRunRewards entry");
            var r1 = dualRewards[0];
            Assert(r1.SongCurrencyEarned > 1000, $"Dual-wield Gold Expert FC payout > $1000 (got ${r1.SongCurrencyEarned})");

            var stats1 = db.ComputeAggregateStats(mainAcc.Id);
            Assert(stats1.TotalSongsCompleted == 1, $"Dual-wield deduplicates song count by RunId (got {stats1.TotalSongsCompleted})");
            Assert(stats1.UniqueSongsCompleted == 1, "Unique song count is 1");
            Assert(stats1.HasRealGuitar && stats1.HasGuitar && stats1.HasVocals, "Dual-wield credits both Real Guitar/Guitar and Vocals families");

            var unlockedIds1 = new HashSet<string>(r1.NewlyUnlocked.Select(a => a.Id));
            Assert(unlockedIds1.Contains("first_gig"), "Unlocked first_gig");
            Assert(unlockedIds1.Contains("one_person_band"), "Unlocked one_person_band (dual-wield)");
            Assert(unlockedIds1.Contains("real_deal"), "Unlocked real_deal");
            Assert(unlockedIds1.Contains("real_guitar_expert"), "Unlocked real_guitar_expert");
            Assert(unlockedIds1.Contains("real_guitar_fc"), "Unlocked real_guitar_fc");
            Assert(unlockedIds1.Contains("flawless_fretwork"), "Unlocked flawless_fretwork");
            Assert(unlockedIds1.Contains("flawless_singing"), "Unlocked flawless_singing");
            Assert(unlockedIds1.Contains("solid_gold_baby"), "Unlocked solid_gold_baby");
            Assert(unlockedIds1.Contains("streak_500"), "Unlocked streak_500");
            Assert(unlockedIds1.Contains("overdrive_overdose"), "Unlocked overdrive_overdose");
            Assert(unlockedIds1.Contains("full_band_flawless"), "Unlocked full_band_flawless");
            Assert(unlockedIds1.Contains("unison_master"), "Unlocked unison_master");
            // Multi-pass check: rewards from those achievements easily exceed $5,000, so making_bank MUST unlock in the SAME run!
            Assert(unlockedIds1.Contains("making_bank"), "Multi-pass unlocked making_bank in same run!");

            long balanceAfterRun1 = db.GetAccount(mainAcc.Id)!.CurrencyBalance;
            Assert(balanceAfterRun1 == r1.NewBalance && balanceAfterRun1 == r1.TotalCurrencyEarned,
                $"Balance matches earned total (${balanceAfterRun1} == ${r1.TotalCurrencyEarned})");

            // 3. Repeat play of same song pays 60% and never double-unlocks achievements
            var repeatRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_wonderwall",
                SongName = "Wonderwall",
                SongSpeed = 1.0f,
                BandScore = 100_000,
                BandStars = 5,
                HumanBandSize = 1,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        ProfileId = guitarRig,
                        Instrument = Instrument.FiveFretGuitar,
                        GameMode = GameMode.FiveFretGuitar,
                        Difficulty = Difficulty.Medium,
                        Score = 100_000,
                        Stars = 5,
                        Percent = 0.96f,
                        MaxCombo = 80,
                        IsFc = false,
                        IsScoreValid = true,
                    },
                },
            };

            long expectedRepeat = CurrencyPayoutCalculator.ComputeSongPayout(
                new[] { new SeatPayoutInput(Instrument.FiveFretGuitar, GameMode.FiveFretGuitar, Difficulty.Medium, 5, false) },
                humanBandSize: 1,
                priorBestStarsOnSong: 6,
                songSpeed: 1.0f);
            long expectedFresh = CurrencyPayoutCalculator.ComputeSongPayout(
                new[] { new SeatPayoutInput(Instrument.FiveFretGuitar, GameMode.FiveFretGuitar, Difficulty.Medium, 5, false) },
                humanBandSize: 1,
                priorBestStarsOnSong: 0,
                songSpeed: 1.0f);
            Assert(expectedRepeat < expectedFresh, $"Repeat payout (${expectedRepeat}) < fresh payout (${expectedFresh})");

            var repeatRewards = AccountProgressionService.ProcessSongCompletion(db, engine, repeatRun);
            Assert(repeatRewards[0].SongCurrencyEarned == expectedRepeat, "Repeat run credited 60% payout");
            Assert(repeatRewards[0].NewlyUnlocked.Count == 0, "No duplicate achievement unlocks on repeat run");

            // 4. Slowed-down song (< 1.0x) and invalid score (UnfailSong) grant $0 and no unlocks
            var slowRun = new AccountSongRunContext
            {
                SongHash = "hash_slow",
                SongName = "Slow Song",
                SongSpeed = 0.75f,
                HumanBandSize = 1,
                Seats = new List<AccountRunSeatSummary>
                {
                    new() { AccountId = friendAcc.Id, Instrument = Instrument.FiveFretBass, GameMode = GameMode.FiveFretGuitar, Difficulty = Difficulty.Expert, Stars = 6, IsFc = true, IsScoreValid = true }
                }
            };
            Assert(AccountProgressionService.ProcessSongCompletion(db, engine, slowRun).Count == 0,
                "Slowed song (<1.0x) produces zero progression");

            // 5. Core-4 Renaissance Rocker + Band Savior (only savior gets Band Savior, not the failed player!) + Difficulty Ladder + Setlist
            var coopRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_yesterday",
                SongName = "Yesterday",
                SongSpeed = 1.0f,
                BandScore = 1_100_000,
                BandStars = 5,
                HumanBandSize = 2,
                BandRevives = 1,
                SetlistSongsCompleted = 3,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        ProfileId = Guid.NewGuid(),
                        Instrument = Instrument.FiveFretBass,
                        GameMode = GameMode.FiveFretGuitar,
                        Difficulty = Difficulty.Hard,
                        Score = 500_000,
                        Stars = 5,
                        Percent = 0.98f,
                        MaxCombo = 200,
                        IsFc = false,
                        StarPowerRevives = 0, // Did NOT revive
                        IsScoreValid = true,
                    },
                    new()
                    {
                        AccountId = friendAcc.Id,
                        ProfileId = Guid.NewGuid(),
                        Instrument = Instrument.ProDrums,
                        GameMode = GameMode.FourLaneDrums,
                        Difficulty = Difficulty.Expert,
                        Score = 600_000,
                        Stars = 5,
                        Percent = 0.97f,
                        MaxCombo = 300,
                        IsFc = false,
                        StarPowerRevives = 1, // Revived bandmate!
                        IsScoreValid = true,
                    },
                },
            };
            var coopRewards = AccountProgressionService.ProcessSongCompletion(db, engine, coopRun);
            Assert(coopRewards.Count == 2, "Co-op credits both accounts");
            var mainCoop = coopRewards.Single(r => r.AccountId == mainAcc.Id);
            var friendCoop = coopRewards.Single(r => r.AccountId == friendAcc.Id);
            Assert(!mainCoop.NewlyUnlocked.Any(a => a.Id == "band_savior"), "Non-reviving player did NOT get band_savior");
            Assert(friendCoop.NewlyUnlocked.Any(a => a.Id == "band_savior"), "Reviving player unlocked band_savior");
            Assert(mainCoop.NewlyUnlocked.Any(a => a.Id == "million_point_club"), "Unlocked million_point_club");
            Assert(mainCoop.NewlyUnlocked.Any(a => a.Id == "moving_on_up"), "Unlocked moving_on_up (5* Medium, Hard, Expert)");
            Assert(mainCoop.NewlyUnlocked.Any(a => a.Id == "setlist_survivor"), "Unlocked setlist_survivor (3-song setlist)");

            // Complete Drums on mainAcc to finish Core-4 (Guitar + Vocals + Bass + Drums) -> Renaissance Rocker
            var drumsRun = new AccountSongRunContext
            {
                SongHash = "hash_drums",
                SongName = "Ain't No Reason",
                SongSpeed = 1.0f,
                HumanBandSize = 1,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        ProfileId = Guid.NewGuid(),
                        Instrument = Instrument.ProDrums,
                        GameMode = GameMode.FourLaneDrums,
                        Difficulty = Difficulty.Hard,
                        Score = 120_000,
                        Stars = 5,
                        Percent = 0.94f,
                        MaxCombo = 150,
                        IsFc = false,
                        IsScoreValid = true,
                    },
                },
            };
            var drumsRewards = AccountProgressionService.ProcessSongCompletion(db, engine, drumsRun);
            Assert(drumsRewards[0].NewlyUnlocked.Any(a => a.Id == "renaissance_rocker"),
                "Unlocked renaissance_rocker after completing Guitar, Bass, Drums, and Vocals");

            // 6. Milestone 2: Badge drops, auto-equip, Big Spender guard, equip/unequip, mastery tracks
            var allBadges = engine.GetAllBadges();
            Assert(allBadges.Count == 22, $"Catalog defines 22 flex badges (got {allBadges.Count})");
            Assert(allBadges.All(b => !string.IsNullOrWhiteSpace(b.Tag) && b.ColorHex.StartsWith("#")),
                "All 22 badges have non-empty tags and hex colors");

            Assert(!unlockedIds1.Contains("big_spender"),
                "Free badge drops (CostPaid=0) must NOT falsely trigger big_spender");
            Assert(!string.IsNullOrWhiteSpace(r1.AutoEquippedBadgeId),
                $"First badge earned was auto-equipped ({r1.AutoEquippedBadgeId})");
            Assert(r1.NewlyGrantedUnlockIds.Contains("badge_real_virtuoso"),
                "Real Virtuoso achievement auto-dropped badge_real_virtuoso");
            Assert(db.GetOwnedBadges(mainAcc.Id).Count >= 10,
                $"Main account owns unlocked badges (got {db.GetOwnedBadges(mainAcc.Id).Count})");
            Assert(db.SetEquippedBadge(mainAcc.Id, "badge_real_virtuoso"),
                "Equipped owned badge_real_virtuoso");
            Assert(db.GetAccount(mainAcc.Id)!.EquippedBadgeId == "badge_real_virtuoso",
                "EquippedBadgeId persisted in accounts.db");
            Assert(!db.SetEquippedBadge(mainAcc.Id, "badge_century"),
                "Equipping unowned badge is rejected");
            Assert(db.SetEquippedBadge(mainAcc.Id, null),
                "Unequipping badge clears EquippedBadgeId");
            Assert(db.GetAccount(mainAcc.Id)!.EquippedBadgeId == string.Empty,
                "EquippedBadgeId cleared");

            // Track mastery summary check
            var progress = engine.BuildProgressList(db.ComputeAggregateStats(mainAcc.Id), db.GetUnlockedAchievements(mainAcc.Id));
            var tracks = engine.BuildTrackSummaries(progress);
            var rgTrack = tracks.SingleOrDefault(t => t.TrackId == "RealGuitar");
            Assert(rgTrack != null && rgTrack.TotalCount == 3 && rgTrack.UnlockedCount == 3 && rgTrack.Percent == 100,
                $"RealGuitar track mastered 3/3 100% (got {rgTrack?.UnlockedCount}/{rgTrack?.TotalCount})");
            var guitarTrack = tracks.SingleOrDefault(t => t.TrackId == "Guitar");
            Assert(guitarTrack != null && guitarTrack.Percent == 100,
                $"Guitar mastery track 100% independently of Keys/Drums");

            // Backfill test: unlock an achievement directly via DB without granting its badge, then backfill
            var legacyAcc = db.CreateAccount("Legacy Player");
            Assert(db.TryUnlockAchievement(legacyAcc.Id, "first_gig", "First Gig", 150, out long legacyBal),
                "Simulated M1 achievement unlock without badge drop");
            Assert(db.GetOwnedBadges(legacyAcc.Id).Count == 0, "Legacy account starts with 0 badges");
            int backfilled = AccountProgressionService.BackfillAchievementUnlocks(db, engine, legacyAcc.Id);
            Assert(backfilled == 1, $"Backfill granted 1 missing badge (got {backfilled})");
            Assert(db.GetOwnedBadges(legacyAcc.Id).Count == 1, "Legacy account now owns badge_first_gig");
            Assert(db.GetAccount(legacyAcc.Id)!.CurrencyBalance == legacyBal, "Backfill did not alter balance");
            Assert(db.GetAccount(legacyAcc.Id)!.EquippedBadgeId == "badge_first_gig", "Backfill auto-equipped first badge");

            // Additive SQLite migration test from M1 schema (without EquippedBadgeId column)
            string legacyDbPath = Path.Combine(Path.GetTempPath(), $"yarg-m1-migrate-{Guid.NewGuid():N}.db");
            try
            {
                using (var raw = new SQLite.SQLiteConnection(legacyDbPath))
                {
                    raw.Execute(@"CREATE TABLE PlayerAccounts (
                        Id varchar(36) primary key not null,
                        DisplayName varchar,
                        CurrencyBalance bigint,
                        LifetimeCurrencyEarned bigint,
                        TotalFans bigint,
                        CreatedAt bigint,
                        LastPlayedAt bigint
                    )");
                    raw.Execute("INSERT INTO PlayerAccounts (Id, DisplayName, CurrencyBalance, LifetimeCurrencyEarned, TotalFans, CreatedAt, LastPlayedAt) VALUES (?, 'Migrated', 777, 777, 0, 0, 0)",
                        Guid.NewGuid().ToString());
                }

                using (var migratedDb = new AccountDatabase(legacyDbPath))
                {
                    var all = migratedDb.GetAllAccounts();
                    Assert(all.Count == 1 && all[0].DisplayName == "Migrated" && all[0].CurrencyBalance == 777 && all[0].EquippedBadgeId == string.Empty,
                        "M1 -> M2 additive SQLite migration preserved data and added EquippedBadgeId");
                }
            }
            finally
            {
                if (File.Exists(legacyDbPath)) { try { File.Delete(legacyDbPath); } catch { } }
            }

            // 7. Shop unlock + ledger check + Big Spender achievement
            long beforeSpend = db.GetAccount(mainAcc.Id)!.CurrencyBalance;
            Assert(db.TryGrantUnlock(mainAcc.Id, "Venue", "club_neon", 500), "Granted shop unlock for $500");
            Assert(!db.TryGrantUnlock(mainAcc.Id, "Venue", "club_neon", 500), "Duplicate unlock rejected");
            Assert(db.GetAccount(mainAcc.Id)!.CurrencyBalance == beforeSpend - 500, "Spend deducted cleanly");
            Assert(!db.TryApplyCurrencyDelta(friendAcc.Id, -999_999, "Shop", "test", "Overdraw", out _), "Overdraw rejected");
            Assert(db.ComputeAggregateStats(mainAcc.Id).UnlockedItemsCount == 1,
                "Purchased unlocks count = 1 (excludes free achievement badge drops)");

            var ledger = db.GetRecentLedger(mainAcc.Id, 50);
            Assert(ledger.Count >= 15, $"Append-only ledger recorded transactions (got {ledger.Count})");

            // 8. Milestone 3: Band Entity, Split Career Tracks (Arena vs Session Pro), Hybrid + Guest, Era/Rank Upgrades
            var band1 = db.CreateBand("The House Band");
            var band2 = db.CreateBand("Friday Night Jam");
            Assert(db.RenameBand(band2.Id, "Couch Legends"), "Renamed Band 2");
            Assert(db.SetActiveBandId(band1.Id) && db.GetActiveBandId() == band1.Id, "Persisted ActiveBandId");
            Assert(db.GetAllBands().Count == 2, "2 Bands persisted");

            // Pure Arena (plastic) run on Band 1
            var arenaOnlyRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_arena_1",
                SongName = "Plastic Anthem",
                SongSpeed = 1.0f,
                BandScore = 250_000,
                BandStars = 5,
                HumanBandSize = 1,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        Instrument = Instrument.FiveFretGuitar,
                        GameMode = GameMode.FiveFretGuitar,
                        Difficulty = Difficulty.Expert,
                        Score = 250_000,
                        Stars = 5,
                        Percent = 0.99f,
                        MaxCombo = 200,
                        StarPowerActivations = 3,
                        IsFc = true,
                        IsScoreValid = true,
                    }
                }
            };
            AccountProgressionService.ProcessSongCompletionWithBand(db, engine, arenaOnlyRun, band1.Id, out var resArena);
            Assert(resArena != null && resArena.TrackMode == CareerTrackMode.Arena, "Pure plastic run -> Arena mode");
            Assert(resArena!.ArenaXpEarned >= 250 && resArena.SessionProXpEarned == 0,
                $"Arena run earned ArenaXp={resArena.ArenaXpEarned}, SessionProXp={resArena.SessionProXpEarned}");
            Assert(resArena.ArenaRankedUp && resArena.NewArenaRank >= 2,
                $"Arena ranked up to Rank {resArena.NewArenaRank} ({resArena.ArenaRankTitle})");

            // Pure Session Pro (Real Guitar) run on Band 1
            var sessionOnlyRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_rg_1",
                SongName = "Wonderwall",
                SongSpeed = 1.0f,
                BandScore = 180_000,
                BandStars = 6,
                HumanBandSize = 1,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        Instrument = Instrument.ProGuitar_22Fret,
                        GameMode = GameMode.ProGuitar,
                        Difficulty = Difficulty.Expert,
                        Score = 180_000,
                        Stars = 6,
                        Percent = 1.0f,
                        MaxCombo = 320,
                        IsFc = true,
                        IsScoreValid = true,
                    }
                }
            };
            AccountProgressionService.ProcessSongCompletionWithBand(db, engine, sessionOnlyRun, band1.Id, out var resSession);
            Assert(resSession != null && resSession.TrackMode == CareerTrackMode.SessionPro, "Real Guitar run -> SessionPro mode");
            Assert(resSession!.SessionProXpEarned >= 250 && resSession.ArenaXpEarned == 0,
                $"SessionPro run earned SessionProXp={resSession.SessionProXpEarned}, ArenaXp={resSession.ArenaXpEarned}");
            Assert(resSession.SessionProRankedUp && resSession.NewSessionProRank >= 2,
                $"Session Pro ranked up to Rank {resSession.NewSessionProRank} ({resSession.SessionProRankTitle})");
            Assert(resSession.EraUpgraded && resSession.NewEra == 2 && resSession.NewTransportName == "Tour Van",
                $"Crossing 500 Fans upgraded Band 1 to Era {resSession.NewEra} ({resSession.NewTransportName}, total {resSession.TotalFansAfter} Fans)");

            // Hybrid run (Real Guitar + Guest Vocals) -> BOTH Arena and Session Pro earn XP, Guest doesn't pollute roster
            var hybridRun = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = "hash_hybrid_1",
                SongName = "Yesterday",
                SongSpeed = 1.0f,
                BandScore = 300_000,
                BandStars = 5,
                HumanBandSize = 2,
                AllHumansFc = false,
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = mainAcc.Id,
                        Instrument = Instrument.ProGuitar_22Fret,
                        GameMode = GameMode.ProGuitar,
                        Difficulty = Difficulty.Hard,
                        Score = 180_000,
                        Stars = 5,
                        Percent = 0.96f,
                        MaxCombo = 150,
                        IsScoreValid = true,
                    },
                    new()
                    {
                        AccountId = Guid.Empty, // Guest singer!
                        Instrument = Instrument.Vocals,
                        GameMode = GameMode.Vocals,
                        Difficulty = Difficulty.Medium,
                        Score = 120_000,
                        Stars = 5,
                        Percent = 0.94f,
                        MaxCombo = 40,
                        IsScoreValid = true,
                    }
                }
            };
            AccountProgressionService.ProcessSongCompletionWithBand(db, engine, hybridRun, band1.Id, out var resHybrid);
            Assert(resHybrid != null && resHybrid.TrackMode == CareerTrackMode.Hybrid, "Mixed plastic + real run -> Hybrid mode");
            Assert(resHybrid!.ArenaXpEarned > 0 && resHybrid.SessionProXpEarned > 0, "Hybrid run earned XP in both tracks");

            var members1 = db.GetBandMembers(band1.Id);
            Assert(members1.Count == 1 && members1[0].RoleLabel.Contains("Real Guitar"),
                $"Band 1 roster has 1 real account (no Guest entry) with updated role '{members1.FirstOrDefault()?.RoleLabel}'");
            Assert(db.GetRecentBandRuns(band1.Id).Count == 3, "Band 1 logged 3 runs");
            Assert(db.GetBand(band2.Id)!.TotalFans == 0 && db.GetBand(band2.Id)!.TotalSongsPlayed == 0,
                "Band 2 remains completely isolated from Band 1 progress");

            var personalStats = db.ComputeAggregateStats(mainAcc.Id);
            Assert(personalStats.PersonalArenaXp > 0 && personalStats.PersonalSessionProXp > 0,
                $"Personal split XP computed (Arena={personalStats.PersonalArenaXp}, SessionPro={personalStats.PersonalSessionProXp})");

            // 9. Milestone 4 & Modular Multi-Tour Catalog: 14 Curated Tours, RequiredSong Normalization, Stock Song Exclusion
            string toursDir = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets\tours";
            string shopPath = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets\shop_catalog.json";
            string rbGhTracksPath = @"C:\Dev\YARG-Workspace\data\rb_gh_tracks.json";
            Assert(Directory.Exists(toursDir) && File.Exists(shopPath), "StreamingAssets/tours/ and shop_catalog.json exist");

            var tourCatalog = TourCatalog.LoadFromDirectoriesOrDefault(toursDir);
            Assert(tourCatalog.Tours.Count == 14, $"Loaded 14 Modular Curated Tours (got {tourCatalog.Tours.Count})");
            Assert(tourCatalog.Gigs.Count == 81, $"Loaded 81 Curated Tour Gigs (got {tourCatalog.Gigs.Count})");
            Assert(tourCatalog.Gigs.Select(g => g.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == tourCatalog.Gigs.Count,
                "All Curated Tour Gig IDs are unique");
            Assert(tourCatalog.GetWagerGigs().Count == 3, "3 Promoter Wager Gigs loaded");

            // Legacy core_tour.json path fallback & legacy JSON payload backward compatibility check
            var legacyPathFallback = TourCatalog.LoadFromFileOrDefault(Path.Combine(toursDir, "core_tour.json"));
            Assert(legacyPathFallback.Tours.Count == 14, "Legacy core_tour.json path auto-falls back to modular tours/");
            string legacyTemp = Path.Combine(Path.GetTempPath(), $"legacy_tour_{Guid.NewGuid():N}.json");
            File.WriteAllText(legacyTemp, "{\"Version\":2,\"Gigs\":[{\"Id\":\"leg_1\",\"CampaignId\":\"leg_c\",\"CampaignName\":\"Legacy Test\",\"RequiredEra\":1,\"Name\":\"Legacy Gig\",\"Slots\":[{\"Kind\":\"PlayerChoice\",\"Label\":\"Pick\"}]}]}");
            try
            {
                var legCat = TourCatalog.LoadFromFileOrDefault(legacyTemp);
                Assert(legCat.Tours.Count == 1 && legCat.Gigs.Count == 1 && legCat.GetTour("leg_c") != null,
                    "Legacy single-file Version 2 JSON format remains 100% backward compatible");
            }
            finally { if (File.Exists(legacyTemp)) File.Delete(legacyTemp); }

            var campaigns = tourCatalog.GetCampaigns(includeWagers: false);
            Assert(campaigns.Count == 13, $"Loaded 13 non-wager curated tours (got {campaigns.Count})");
            Assert(tourCatalog.GetGigsForCampaign("rb1_world_tour").Count == 8, "RB1 World Tour has 8 gigs");
            Assert(tourCatalog.GetGigsForCampaign("rb2_tour").Count == 7, "RB2 Tour Challenge has 7 gigs");
            Assert(tourCatalog.GetGigsForCampaign("rb3_tour").Count == 7, "RB3 Road Challenges has 7 gigs");
            Assert(tourCatalog.GetGigsForCampaign("gh2_encore_run").Count == 6, "GH2 Encore Run has 6 gigs");
            Assert(tourCatalog.GetGigsForCampaign("gh3_career").Count == 8, "GH3 Legends of Rock has 8 tiers");
            foreach (var expectedNew in new[]
            {
                "rb4_rivaltour", "rb_dlc_essentials", "gh1_garage_origins",
                "acoustic_real_guitar_showcase", "90s_grunge_alt_circuit",
                "classic_rock_world_tour", "metal_shred_gauntlet", "indie_pop_spotlight"
            })
            {
                var nt = tourCatalog.GetTour(expectedNew);
                Assert(nt != null && nt.Gigs.Count >= 5 && !string.IsNullOrWhiteSpace(nt.UnlockShopTag),
                    $"Curated tour '{expectedNew}' loaded with {nt?.Gigs.Count ?? 0} gigs and shop tag '{nt?.UnlockShopTag}'");
            }

            // YARG stock song detection tests
            Assert(TourSlotMatcher.IsYargStockSong("yarg"), "yarg detected as stock song");
            Assert(TourSlotMatcher.IsYargStockSong("yargdlc"), "yargdlc detected as stock song");
            Assert(TourSlotMatcher.IsYargStockSong("YARN"), "YARN detected as stock song (case-insensitive)");
            Assert(!TourSlotMatcher.IsYargStockSong("rb1") && !TourSlotMatcher.IsYargStockSong("gh3") && !TourSlotMatcher.IsYargStockSong(""),
                "RB1/GH3/empty are NOT stock songs");

            string saRoot = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets";
            var shopCatalog = ShopCatalog.LoadFromFileOrDefault(shopPath);
            Assert(shopCatalog.Items.Count == 42, $"Loaded 42 Gear Shop items (24 Core + 6 Stage 1 + 12 Pack #1, got {shopCatalog.Items.Count})");
            Assert(shopCatalog.Items.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 42,
                "All 42 Shop Item IDs are unique");
            Assert(shopCatalog.GetAllShopBadges().Count == 13, $"Shop defines 13 equipable badges (got {shopCatalog.GetAllShopBadges().Count})");

            // Verify Tour-Exclusive Gear Pack #1 (4 new 3D guitars, 4 highways, 4 enamel pins, 5 studio heroes) on disk!
            foreach (var packId in new[]
            {
                "shop_guitar_classic_sunburst_tribute", "shop_hw_tour_classic_rock", "shop_badge_tour_classic_rock",
                "shop_guitar_seattle_grunge_worn", "shop_hw_tour_seattle_grunge", "shop_badge_tour_seattle_grunge",
                "shop_guitar_neon_pop_synth", "shop_hw_tour_neon_pop", "shop_badge_tour_neon_pop",
                "shop_guitar_gold_prestige_headliner", "shop_hw_tour_stadium_legends", "shop_badge_tour_stadium_legends",
            })
            {
                var pItem = shopCatalog.GetItem(packId);
                Assert(pItem != null && pItem.UnlockScope != ShopUnlockScope.Core, $"Pack #1 item '{packId}' loaded with tour-gated scope");
                string? preview = pItem?.GetEffectivePreviewImage();
                Assert(!string.IsNullOrWhiteSpace(preview) && File.Exists(Path.Combine(saRoot, preview!)),
                    $"Pack #1 item '{packId}' preview PNG exists at {preview}");
                if (pItem?.Category == "Guitar")
                {
                    string? pkg = pItem.GetEffectiveInstrumentPackage();
                    Assert(!string.IsNullOrWhiteSpace(pkg) && File.Exists(Path.Combine(saRoot, pkg!)),
                        $"Pack #1 3D guitar '{packId}' .yarginst exists at {pkg}");
                }
            }
            var classicTour = tourCatalog.GetTour("classic_rock_world_tour")!;
            var classicRewards = shopCatalog.GetItemsForTour(classicTour);
            Assert(classicRewards.Count >= 3 && classicRewards.Any(i => i.Id == "shop_guitar_classic_sunburst_tribute"),
                $"ShopCatalog.GetItemsForTour(classic_rock) returns {classicRewards.Count} tour rewards including 3D Sunburst guitar");

            // Verify Tier 1 + Tier 2 custom shop art & 3D .yarginst items exist on disk and deserialize cleanly
            var cyanHw = shopCatalog.GetItem("shop_hw_stage_noir_cyan");
            var mapleHw = shopCatalog.GetItem("shop_hw_custom_shop_maple_gold");
            var enamelPin = shopCatalog.GetItem("shop_badge_session_virtuoso");
            var obsidianGuitar = shopCatalog.GetItem("shop_guitar_obsidian_pulse");
            Assert(cyanHw != null && cyanHw.Price == 1 && !string.IsNullOrWhiteSpace(cyanHw.Highway?.BackgroundTexture) &&
                File.Exists(Path.Combine(saRoot, cyanHw.Highway!.BackgroundTexture!)),
                "Stage Noir Anodized Cyan highway ($1) and StreamingAssets PNG verified");
            Assert(mapleHw != null && mapleHw.Price == 1 && !string.IsNullOrWhiteSpace(mapleHw.Highway?.BackgroundTexture) &&
                File.Exists(Path.Combine(saRoot, mapleHw.Highway!.BackgroundTexture!)),
                "Custom Shop Smoked Maple & Gold highway ($1) and StreamingAssets PNG verified");
            Assert(enamelPin != null && enamelPin.Price == 1 && !string.IsNullOrWhiteSpace(enamelPin.BadgeIcon) &&
                File.Exists(Path.Combine(saRoot, enamelPin.BadgeIcon!)) &&
                shopCatalog.GetShopBadgeInfo("shop_badge_session_virtuoso")?.IconPath == enamelPin.BadgeIcon,
                "Session Virtuoso Enamel Pin ($1) and badge icon verified");
            Assert(obsidianGuitar != null && obsidianGuitar.Price == 1 && obsidianGuitar.Category == "Guitar" &&
                !string.IsNullOrWhiteSpace(obsidianGuitar.InstrumentPackage) &&
                File.Exists(Path.Combine(saRoot, obsidianGuitar.InstrumentPackage!)) &&
                !string.IsNullOrWhiteSpace(obsidianGuitar.PreviewImage) &&
                File.Exists(Path.Combine(saRoot, obsidianGuitar.PreviewImage!)),
                "Obsidian Pulse Custom 3D guitar ($1), showroom PNG, and .yarginst package verified");

            // Real installed RB1/RB2/RB3/GH2/GH3 library matching test against rb_gh_tracks.json!
            Assert(File.Exists(rbGhTracksPath), "rb_gh_tracks.json exists for full library resolution verification");
            var realTracksDict = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, List<Newtonsoft.Json.Linq.JObject>>>(
                File.ReadAllText(rbGhTracksPath))!;
            var realLibraryCandidates = new List<TourSongCandidate>();
            int idxCounter = 0;
            foreach (var kv in realTracksDict)
            {
                foreach (var item in kv.Value)
                {
                    int.TryParse(item["year"]?.ToString(), out int yr);
                    realLibraryCandidates.Add(new TourSongCandidate
                    {
                        SongHash = $"real_{kv.Key}_{idxCounter++}",
                        Name = item["name"]?.ToString() ?? string.Empty,
                        Artist = item["artist"]?.ToString() ?? string.Empty,
                        Genre = item["genre"]?.ToString() ?? string.Empty,
                        Year = yr,
                        Source = kv.Key,
                        BandDifficulty = item["diff_band"]?.ToObject<int>() ?? -1,
                        PlayCount = 0,
                    });
                }
            }
            // Inject YARG stock songs into the same pool to verify they are NEVER picked!
            realLibraryCandidates.Add(new TourSongCandidate { SongHash = "stock_1", Name = "Stock YARG Opener", Artist = "YARG", Source = "yarg", Genre = "Rock", Year = 2024, BandDifficulty = 2, IsOfficialSetlist = true });
            realLibraryCandidates.Add(new TourSongCandidate { SongHash = "stock_2", Name = "Stock YARN Track", Artist = "YARN", Source = "yarn", Genre = "Rock", Year = 2024, BandDifficulty = 2, IsOfficialSetlist = true });

            int totalRequiredSlots = 0;
            int matchedRequiredSlots = 0;
            foreach (var gig in tourCatalog.Gigs)
            {
                var rolledReal = TourSlotMatcher.RollSetlist(gig, realLibraryCandidates, new Random(42), null, realLibraryCandidates);
                Assert(rolledReal.Count == gig.Slots.Count, $"Gig {gig.Id} rolled exact slot count");
                Assert(rolledReal.All(s => s.AssignedSong != null && !TourSlotMatcher.IsYargStockSong(s.AssignedSong.Source)),
                    $"Gig {gig.Id} matched every slot without picking any YARG stock song");
                Assert(rolledReal.Select(s => s.AssignedSong!.SongHash).Distinct().Count() == rolledReal.Count,
                    $"Gig {gig.Id} deduplicated all songs");

                foreach (var s in rolledReal)
                {
                    if (s.Rule.Kind == GigSlotKind.RequiredSong)
                    {
                        totalRequiredSlots++;
                        if (s.AssignedSong != null && !s.IsMissingRequiredSong)
                        {
                            matchedRequiredSlots++;
                        }
                        else
                        {
                            Console.Error.WriteLine($"UNMATCHED REQUIRED SONG in {gig.Id}: {s.Rule.RequiredTitle} -- {s.Rule.RequiredArtist} ({s.Rule.RequiredSourceHint})");
                        }
                    }
                }
            }
            Assert(totalRequiredSlots >= 120 && matchedRequiredSlots == totalRequiredSlots,
                $"100% of classic RequiredSongs matched real library ({matchedRequiredSlots}/{totalRequiredSlots})");

            // Edge-case verification on tricky duplicate/variant/meme/diacritic tracks!
            var rb2BossRoll = TourSlotMatcher.RollSetlist(tourCatalog.GetGig("rb2_gig7_impossible_encore")!, realLibraryCandidates, new Random(1));
            Assert(rb2BossRoll[0].AssignedSong!.Name == "Chop Suey",
                $"Chop Suey picked real RB2 master, not meme variant (got '{rb2BossRoll[0].AssignedSong!.Name}')");
            Assert(rb2BossRoll[1].AssignedSong!.Artist.Contains("Mot"),
                $"Ace of Spades matched Motörhead with diacritic normalization (got '{rb2BossRoll[1].AssignedSong!.Artist}')");

            var rb1FinaleRoll = TourSlotMatcher.RollSetlist(tourCatalog.GetGig("rb1_gig8_hall_of_fame")!, realLibraryCandidates, new Random(1));
            Assert(rb1FinaleRoll[4].AssignedSong!.Name == "Green Grass and High Tides",
                $"Green Grass picked full chart, not Vocal Version (got '{rb1FinaleRoll[4].AssignedSong!.Name}')");

            var gh3FinaleRoll = TourSlotMatcher.RollSetlist(tourCatalog.GetGig("gh3_tier8_battle_for_soul")!, realLibraryCandidates, new Random(1));
            Assert(gh3FinaleRoll[0].AssignedSong!.Name == "Cult Of Personality",
                $"Cult Of Personality skipped Mute Test (got '{gh3FinaleRoll[0].AssignedSong!.Name}')");
            Assert(gh3FinaleRoll[4].AssignedSong!.Name == "Through The Fire & Flames",
                $"TTFAF picked standard chart over Co-op/Convert (got '{gh3FinaleRoll[4].AssignedSong!.Name}')");

            var rb1Paranoid = TourSlotMatcher.RollSetlist(tourCatalog.GetGig("rb1_gig5_moderate_headliner")!, realLibraryCandidates, new Random(1))[2].AssignedSong!;
            var gh3Paranoid = TourSlotMatcher.RollSetlist(tourCatalog.GetGig("gh3_tier3_making_video")!, realLibraryCandidates, new Random(1))[3].AssignedSong!;
            Assert(rb1Paranoid.Source == "rb1" && gh3Paranoid.Source == "gh3",
                $"Source hint disambiguated Paranoid (RB1->'{rb1Paranoid.Source}', GH3->'{gh3Paranoid.Source}')");

            // Missing song & Switch Instruments detection tests
            var partialPool = new List<TourSongCandidate>
            {
                new() { SongHash = "only_say_it", Name = "Say It Ain't So", Artist = "Weezer", Source = "rb1", BandDifficulty = 0 },
            };
            var fullOnlyPool = new List<TourSongCandidate>
            {
                new() { SongHash = "only_say_it", Name = "Say It Ain't So", Artist = "Weezer", Source = "rb1", BandDifficulty = 0 },
                new() { SongHash = "unplayable_clash", Name = "Should I Stay or Should I Go", Artist = "The Clash", Source = "rb1", BandDifficulty = 0 },
            };
            var rb1Gig1 = tourCatalog.GetGig("rb1_gig1_basement_warmup")!;
            var partialRoll = TourSlotMatcher.RollSetlist(rb1Gig1, partialPool, new Random(1), null, fullOnlyPool);
            Assert(partialRoll[0].AssignedSong != null && !partialRoll[0].IsMissingRequiredSong, "Slot 1 installed & playable");
            Assert(partialRoll[1].AssignedSong == null && partialRoll[1].InstalledButUnplayableForBand && !partialRoll[1].IsMissingRequiredSong,
                "Slot 2 detected as InstalledButUnplayableForBand (Switch Instruments)");
            Assert(partialRoll[2].AssignedSong == null && partialRoll[2].IsMissingRequiredSong && !partialRoll[2].InstalledButUnplayableForBand,
                "Slot 3 detected as MissingRequiredSong (Import Required)");

            var readinessPartial = TourSlotMatcher.EvaluateGigReadiness(rb1Gig1, partialPool, fullOnlyPool);
            Assert(readinessPartial.InstalledPlayable == 1 && readinessPartial.InstalledWrongInstrument == 1 && readinessPartial.MissingRequired == 1 && !readinessPartial.IsFullyReady,
                "EvaluateGigReadiness reports exact 1 playable / 1 wrong instrument / 1 missing breakdown");

            // Stock song exclusion on dynamic/blind/player-choice slots
            var mixedDynamicPool = new List<TourSongCandidate>
            {
                new() { SongHash = "custom_1", Name = "Wonderwall", Artist = "Oasis", Source = "custom", PlayCount = 0, BandDifficulty = 2 },
                new() { SongHash = "custom_2", Name = "Yesterday", Artist = "The Beatles", Source = "custom", PlayCount = 0, BandDifficulty = 1 },
                new() { SongHash = "yarg_stock", Name = "YARG Default", Artist = "YARG", Source = "yarg", PlayCount = 0, BandDifficulty = 1, IsOfficialSetlist = true },
            };
            var dynamicTestGig = new TourGigDefinition
            {
                Id = "dyn_test",
                Name = "Dynamic Test",
                Slots = new()
                {
                    new GigSlotRule { Kind = GigSlotKind.BlindAudition, Label = "Blind" },
                    new GigSlotRule { Kind = GigSlotKind.PlayerChoice, Label = "Choice" },
                }
            };
            for (int seed = 0; seed < 20; seed++)
            {
                var rDyn = TourSlotMatcher.RollSetlist(dynamicTestGig, mixedDynamicPool, new Random(seed));
                Assert(rDyn.All(s => s.AssignedSong != null && !TourSlotMatcher.IsYargStockSong(s.AssignedSong.Source)),
                    $"Seed {seed}: Dynamic/Blind/PlayerChoice never picked YARG stock song");
            }

            // Headliner Gig completion -> Bonus Cash + Bonus Fans + Forge Token + PassedGigIds
            var headliner = tourCatalog.GetGig("rb1_gig3_apprentice_headliner")!;
            int tokensBefore = db.GetAccount(mainAcc.Id)!.ForgeTokens;
            long cashBeforeGig = db.GetAccount(mainAcc.Id)!.CurrencyBalance;
            var gigRes = TourProgressionService.CompleteGig(
                db,
                engine,
                band2.Id,
                headliner,
                new List<TourGigSongOutcome>
                {
                    new() { SongHash = "h_1", SongName = "Blitzkrieg Bop", BandStars = 5, AverageHumanPercent = 0.98f },
                    new() { SongHash = "h_2", SongName = "Black Hole Sun", BandStars = 4, AverageHumanPercent = 0.94f },
                    new() { SongHash = "h_3", SongName = "Sabotage", BandStars = 5, AverageHumanPercent = 0.96f },
                },
                new[] { mainAcc.Id });
            Assert(gigRes.Passed && gigRes.ForgeTokensAwarded == 1, "Headliner gig passed and awarded 1 Forge Token");
            Assert(db.GetAccount(mainAcc.Id)!.ForgeTokens == tokensBefore + 1, "Forge Token persisted in accounts.db");
            Assert(db.GetAccount(mainAcc.Id)!.CurrencyBalance == cashBeforeGig + headliner.BonusCash,
                "Gig bonus cash credited to account");
            Assert(db.GetPassedGigIds(band2.Id).Contains(headliner.Id), "Gig marked cleared for Band 2");
            Assert(db.GetBand(band2.Id)!.TotalGigsCompleted == 1, "Band 2 TotalGigsCompleted incremented");

            // Label Scout condition failure test (avg 3.0* < 4.0* required)
            var failedScout = TourProgressionService.CompleteGig(
                db,
                engine,
                band2.Id,
                headliner,
                new List<TourGigSongOutcome>
                {
                    new() { SongHash = "h_1", SongName = "Blitzkrieg Bop", BandStars = 3, AverageHumanPercent = 0.85f },
                    new() { SongHash = "h_2", SongName = "Black Hole Sun", BandStars = 3, AverageHumanPercent = 0.84f },
                    new() { SongHash = "h_3", SongName = "Sabotage", BandStars = 3, AverageHumanPercent = 0.82f },
                },
                new[] { mainAcc.Id });
            Assert(!failedScout.Passed && failedScout.BonusCashAwardedPerAccount == 0 && failedScout.ForgeTokensAwarded == 0,
                "Label Scout gig failed cleanly when star average fell short");

            // 10. Milestone 5: Promoter Wager Gig buy-in escrow, forfeit on fail, and payout on pass
            var wagerGig = tourCatalog.GetGig("wager_underground")!;
            long cashPreWager = db.GetAccount(mainAcc.Id)!.CurrencyBalance;
            Assert(TourProgressionService.TryEscrowWagerBuyIn(db, mainAcc.Id, wagerGig, out _),
                "Escrowed $1,000 Wager buy-in");
            Assert(db.GetAccount(mainAcc.Id)!.CurrencyBalance == cashPreWager - 1000,
                "Buy-in deducted upfront");

            // Fail the wager (abort / NoSafetyNet fail) -> buy-in forfeited!
            var failedWager = TourProgressionService.CompleteGig(
                db, engine, band2.Id, wagerGig,
                new List<TourGigSongOutcome> { new() { SongHash = "h_ww", BandStars = 2, AverageHumanPercent = 0.70f, Failed = true } },
                new[] { mainAcc.Id });
            Assert(!failedWager.Passed && db.GetAccount(mainAcc.Id)!.CurrencyBalance == cashPreWager - 1000,
                "Failed wager forfeited $1,000 buy-in with $0 payout");

            // Win the wager -> +$2,500 Cash + 800 Fans + 1 Forge Token + Era 2 upgrade on Band 2!
            Assert(TourProgressionService.TryEscrowWagerBuyIn(db, mainAcc.Id, wagerGig, out _), "Escrowed 2nd wager");
            var wonWager = TourProgressionService.CompleteGig(
                db, engine, band2.Id, wagerGig,
                new List<TourGigSongOutcome>
                {
                    new() { SongHash = "h_ww", BandStars = 5, AverageHumanPercent = 0.96f },
                    new() { SongHash = "h_yd", BandStars = 5, AverageHumanPercent = 0.97f },
                    new() { SongHash = "h_anr", BandStars = 4, AverageHumanPercent = 0.95f },
                },
                new[] { mainAcc.Id });
            Assert(wonWager.Passed && wonWager.BonusCashAwardedPerAccount == 2500 && wonWager.ForgeTokensAwarded == 1,
                "Wager win paid $2,500 + 1 Forge Token");
            Assert(wonWager.EraUpgraded && wonWager.NewEra == 2,
                $"Wager win fans upgraded Band 2 to Era {wonWager.NewEra}");

            // 11. Milestone 5: Gear Shop Era-gating, Purchase, Big Spender auto-unlock, Duplicate reject, Shop Badge equip
            var shopAccount = db.CreateAccount("Shopper");
            db.TryApplyCurrencyDelta(shopAccount.Id, 2000, "Seed", "test", "Test funds", out _);
            var era4Prestige = shopCatalog.GetItem("shop_hw_solid_gold")!;
            Assert(!TourProgressionService.PurchaseShopItem(db, engine, shopAccount.Id, bandEra: 1, era4Prestige, out _, out _),
                "Era 4 Prestige highway rejected when Band is in Era 1");

            var era1Badge = shopCatalog.GetItem("shop_badge_garage_punk")!;
            Assert(TourProgressionService.PurchaseShopItem(db, engine, shopAccount.Id, bandEra: 1, era1Badge, out _, out var shopUnlocks),
                "Purchased Era 1 shop badge for $250");
            Assert(shopUnlocks.Any(a => a.Id == "big_spender"),
                "First Gear Shop purchase immediately unlocked Big Spender (+$300)!");
            Assert(db.SetEquippedBadge(shopAccount.Id, era1Badge.Id),
                "Shop-purchased badge equipped cleanly via SetEquippedBadge");
            Assert(!TourProgressionService.PurchaseShopItem(db, engine, shopAccount.Id, bandEra: 1, era1Badge, out _, out _),
                "Duplicate Gear Shop purchase rejected");
            Assert(TourProgressionService.PurchaseShopItem(db, engine, shopAccount.Id, bandEra: 1, obsidianGuitar!, out _, out _),
                "Purchased 3D Stage Guitar 'Obsidian Pulse Custom' for $1");
            Assert(db.OwnsUnlock(shopAccount.Id, "Guitar", "shop_guitar_obsidian_pulse"),
                "3D Stage Guitar unlock persisted in accounts.db");
            Assert(era4Prestige.GetDeterministicPresetGuid() == era4Prestige.GetDeterministicPresetGuid() &&
                   era4Prestige.GetDeterministicPresetGuid() != Guid.Empty,
                "Shop items generate deterministic preset GUIDs");

            // 12. Stage 1: DynamicTourGenerator + TourCatalogIndex (2,000+ synthetic tours, < 5ms search!)
            var syntheticLib = new List<TourSongCandidate>(6600);
            // Add Taylor Swift with 5 songs in scrambled difficulty order to verify ascending sort
            syntheticLib.Add(new TourSongCandidate { SongHash = "ts_5", Name = "Cruel Summer", Artist = "Taylor Swift", Genre = "Pop", Year = 2019, Source = "customs", BandDifficulty = 5 });
            syntheticLib.Add(new TourSongCandidate { SongHash = "ts_1", Name = "Love Story", Artist = "Taylor Swift", Genre = "Pop", Year = 2008, Source = "customs", BandDifficulty = 1 });
            syntheticLib.Add(new TourSongCandidate { SongHash = "ts_3", Name = "Blank Space", Artist = "Taylor Swift", Genre = "Pop", Year = 2014, Source = "customs", BandDifficulty = 2 });
            syntheticLib.Add(new TourSongCandidate { SongHash = "ts_4", Name = "Anti-Hero", Artist = "Taylor Swift", Genre = "Pop", Year = 2022, Source = "customs", BandDifficulty = 4 });
            syntheticLib.Add(new TourSongCandidate { SongHash = "ts_2", Name = "You Belong With Me", Artist = "Taylor Swift", Genre = "Pop", Year = 2008, Source = "customs", BandDifficulty = 1 });
            // Add a 2-song artist (must NOT produce an Artist Cover Band tour)
            syntheticLib.Add(new TourSongCandidate { SongHash = "two_1", Name = "One Hit", Artist = "Two Song Duo", Genre = "Indie", Year = 2021, Source = "rbdlc", BandDifficulty = 2 });
            syntheticLib.Add(new TourSongCandidate { SongHash = "two_2", Name = "Second Song", Artist = "Two Song Duo", Genre = "Indie", Year = 2022, Source = "rbdlc", BandDifficulty = 3 });

            string[] synthGenres = { "Classic Rock", "Grunge", "Heavy Metal", "Indie", "Pop", "Punk" };
            int[] synthYears = { 1975, 1984, 1994, 2005, 2015, 2023 };
            string[] synthSources = { "rbdlc", "rb4dlc", "ghwt", "ghm", "customs" };
            for (int a = 0; a < 2050; a++)
            {
                string artistName = $"Synth Band {a:D4}";
                string g = synthGenres[a % synthGenres.Length];
                int yr = synthYears[a % synthYears.Length];
                string src = synthSources[a % synthSources.Length];
                for (int s = 0; s < 3; s++)
                {
                    syntheticLib.Add(new TourSongCandidate
                    {
                        SongHash = $"syn_{a}_{s}",
                        Name = $"Track {s + 1} by {artistName}",
                        Artist = artistName,
                        Genre = g,
                        Year = yr,
                        Source = src,
                        BandDifficulty = (s * 2) % 7,
                    });
                }
            }

            var tourIndex = new TourCatalogIndex();
            tourIndex.Rebuild(tourCatalog.Tours, syntheticLib);
            Assert(tourIndex.TotalTourCount >= 2070, $"TourCatalogIndex built >= 2,070 tours (got {tourIndex.TotalTourCount})");
            Assert(tourIndex.GetTour("artist_two_song_duo") == null, "Artists with < 3 songs do NOT spawn cover-band tours");

            var tsTour = tourIndex.GetTour("artist_taylor_swift");
            Assert(tsTour != null && tsTour.IsDynamic && tsTour.Category == TourCategory.Artist && tsTour.Name == "Taylor Swift Tribute Tour",
                $"Taylor Swift Tribute Tour synthesized cleanly (gigs={tsTour?.GigCount ?? 0})");
            // Verify ascending difficulty order of required tracks
            var tsSlotTitles = tsTour!.Gigs.SelectMany(g => g.Slots).Select(s => s.RequiredTitle).ToList();
            Assert(tsSlotTitles.Count == 5 && tsSlotTitles[0] == "Love Story" && tsSlotTitles[4] == "Cruel Summer",
                $"Taylor Swift tracks sorted ascending by difficulty ({string.Join(" -> ", tsSlotTitles)})");

            Assert(tourIndex.GetTour("genre_classic_rock") != null && tourIndex.GetTour("genre_grunge") != null,
                "Genre dynamic tours generated for genres with >= 6 songs");
            Assert(tourIndex.GetTour("decade_1970s") != null && tourIndex.GetTour("decade_1990s") != null && tourIndex.GetTour("decade_2020s") != null,
                "Decade dynamic tours generated for decades 1970s..2020s");
            Assert(tourIndex.GetTour("source_rbdlc") != null && tourIndex.GetTour("source_ghwt") != null,
                "Source/DLC pack dynamic tours generated for installed packs");

            // Search speed benchmark across 2,070+ tours (warm up JIT once, then time)
            _ = tourIndex.Search("taylor swift");
            var swSearch = System.Diagnostics.Stopwatch.StartNew();
            var tsHits = tourIndex.Search("taylor swift");
            swSearch.Stop();
            Assert(tsHits.Count >= 1 && tsHits[0].Id == "artist_taylor_swift",
                "Searching 'taylor swift' returns Taylor Swift Tribute Tour #1");
            Assert(swSearch.Elapsed.TotalMilliseconds < 25.0,
                $"Search across {tourIndex.TotalTourCount} tours finished fast ({swSearch.Elapsed.TotalMilliseconds:0.00} ms)");
            var artistOnly = tourIndex.Search("synth band 1024", TourCategory.Artist);
            Assert(artistOnly.Count == 1 && artistOnly[0].Id == "artist_synth_band_1024",
                "Category-filtered search isolates exact artist tour");

            // 13. Stage 1: Strictly Additive SQLite Migration from Pre-Stage-1 Bands Schema
            string legacyBandsDbPath = Path.Combine(Path.GetTempPath(), $"yarg_legacy_bands_{Guid.NewGuid():N}.db");
            try
            {
                using (var rawConn = new SQLite.SQLiteConnection(legacyBandsDbPath))
                {
                    rawConn.Execute(@"CREATE TABLE Bands (
                        Id varchar(36) PRIMARY KEY,
                        BandName varchar,
                        CurrentEra integer,
                        TransportTier integer,
                        TotalFans bigint,
                        ArenaXp bigint,
                        SessionProXp bigint,
                        TotalSongsPlayed integer,
                        TotalGigsCompleted integer,
                        CreatedAt bigint,
                        LastPlayedAt bigint
                    )");
                    var legBandId = Guid.NewGuid();
                    rawConn.Execute(
                        "INSERT INTO Bands (Id, BandName, CurrentEra, TransportTier, TotalFans, ArenaXp, SessionProXp, TotalSongsPlayed, TotalGigsCompleted, CreatedAt, LastPlayedAt) VALUES (?, ?, 2, 1, 750, 400, 200, 12, 3, 0, 0)",
                        legBandId.ToString("D"), "Legacy Preserved Band");
                }

                using var migratedDb = new AccountDatabase(legacyBandsDbPath);
                var migratedBands = migratedDb.GetAllBands();
                Assert(migratedBands.Count == 1 && migratedBands[0].BandName == "Legacy Preserved Band" && migratedBands[0].TotalFans == 750,
                    "Additive SQLite migration preserved 100% of existing Band rows");
                Assert(migratedBands[0].ActiveTourId == string.Empty &&
                       migratedBands[0].ActiveTourName == string.Empty &&
                       migratedBands[0].ActiveTourSnapshotJson == string.Empty,
                    "Additive ActiveTourId/Name/SnapshotJson columns backfilled to empty string (not NULL)");
                Assert(migratedDb.GetBandCompletedTours(migratedBands[0].Id).Count == 0,
                    "Additive BandCompletedTours table created cleanly");
            }
            finally
            {
                if (File.Exists(legacyBandsDbPath))
                {
                    try { File.Delete(legacyBandsDbPath); } catch { }
                }
            }

            // 14. Stage 1: Active Tour Commitment, Persistence Across Restart, Auto-Completion, and Deliberate Abandon
            var commitBand = db.CreateBand("Commitment Crew");
            var commitAcc = db.CreateAccount("Tour Captain");
            // Create a 2-gig dynamic Artist Cover Band tour to test full lifecycle
            var twoGigTour = new TourDefinition
            {
                Id = "artist_test_duo",
                Name = "Test Duo Tribute Tour",
                Category = TourCategory.Artist,
                IsDynamic = true,
                CompletionBonusCash = 1000,
                CompletionBonusFans = 600,
                CompletionForgeTokens = 1,
                UnlockShopTag = "artist_cover",
                Gigs = new List<TourGigDefinition>
                {
                    new() { Id = "artist_test_duo_g1", Name = "Opening Set", RequiredEra = 1, BonusCash = 200, BonusFans = 100, Slots = new() { new GigSlotRule { Kind = GigSlotKind.PlayerChoice } } },
                    new() { Id = "artist_test_duo_g2", Name = "Encore Finale", RequiredEra = 1, BonusCash = 300, BonusFans = 150, Slots = new() { new GigSlotRule { Kind = GigSlotKind.PlayerChoice } } },
                },
            };
            Assert(TourProgressionService.CommitBandToTour(db, commitBand.Id, twoGigTour), "Committed Band to dynamic Artist Tribute Tour");
            var reloadedBand = db.GetBand(commitBand.Id)!;
            Assert(reloadedBand.ActiveTourId == "artist_test_duo" && reloadedBand.ActiveTourName == "Test Duo Tribute Tour",
                "ActiveTourId and ActiveTourName persisted in Bands table");
            var restoredDynamic = TourProgressionService.TryRestoreActiveTour(reloadedBand, tourCatalog);
            Assert(restoredDynamic != null && restoredDynamic.Id == "artist_test_duo" && restoredDynamic.Gigs.Count == 2,
                "Dynamic tour snapshot survived restart via TryRestoreActiveTour");

            // Complete Gig 1 of 2 -> NOT yet tour completed, ActiveTourId remains committed
            var cRes1 = TourProgressionService.CompleteGig(db, engine, commitBand.Id, twoGigTour.Gigs[0],
                new List<TourGigSongOutcome> { new() { SongHash = "s1", BandStars = 5, AverageHumanPercent = 0.98f } },
                new[] { commitAcc.Id });
            Assert(cRes1.Passed && !cRes1.TourCompleted && db.GetBand(commitBand.Id)!.ActiveTourId == "artist_test_duo",
                "Clearing Gig 1/2 keeps ActiveTourId committed");

            // Complete Gig 2 of 2 -> Auto-detects Tour Completion, pays bonus, records BandCompletedTours, clears ActiveTourId!
            var cRes2 = TourProgressionService.CompleteGig(db, engine, commitBand.Id, twoGigTour.Gigs[1],
                new List<TourGigSongOutcome> { new() { SongHash = "s2", BandStars = 5, AverageHumanPercent = 0.99f } },
                new[] { commitAcc.Id });
            Assert(cRes2.Passed && cRes2.TourCompleted && cRes2.CompletedTourId == "artist_test_duo",
                "Clearing final gig auto-detected Tour Completion!");
            Assert(cRes2.TourCompletionBonusCash == 1000 && cRes2.TourCompletionBonusFans == 600 && cRes2.TourCompletionForgeTokens == 1,
                "Tour Completion bonuses populated on result");
            Assert(db.GetBand(commitBand.Id)!.ActiveTourId == string.Empty,
                "ActiveTourId automatically cleared on Tour Completion so band can pick next tour");
            Assert(db.IsTourCompletedByBand(commitBand.Id, "artist_test_duo") &&
                   db.GetBandCompletedTourIds(commitBand.Id).Contains("artist_test_duo"),
                "BandCompletedTours persisted completed tour");
            Assert(db.GetAccount(commitAcc.Id)!.ForgeTokens >= 1 && db.GetAccount(commitAcc.Id)!.CurrencyBalance >= 1500,
                $"Tour Completion bonus cash (${db.GetAccount(commitAcc.Id)!.CurrencyBalance}) & Forge Token credited");

            // Deliberate Abandon Tour test
            var grungeTour = tourCatalog.GetTour("90s_grunge_alt_circuit")!;
            Assert(TourProgressionService.CommitBandToTour(db, commitBand.Id, grungeTour), "Committed band to 90s Grunge tour");
            Assert(db.GetBand(commitBand.Id)!.ActiveTourId == "90s_grunge_alt_circuit", "ActiveTourId set to 90s Grunge");
            Assert(db.AbandonBandActiveTour(commitBand.Id) && db.GetBand(commitBand.Id)!.ActiveTourId == string.Empty,
                "Deliberate AbandonBandActiveTour cleared ActiveTourId cleanly");

            // 15. Stage 1: Contextual Tour-Gated Gear Shop Visibility & Purchase Enforcement
            var freshBand = db.CreateBand("Fresh Era1 Band");
            var freshShopper = db.CreateAccount("Fresh Shopper");
            db.TryApplyCurrencyDelta(freshShopper.Id, 10_000, "Seed", "test", "Test shop wallet", out _);

            var noTourVisible = shopCatalog.GetVisibleItemsForBand(
                freshBand,
                completedTourIds: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                ownedItemIds: new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            Assert(noTourVisible.All(i => i.UnlockScope == ShopUnlockScope.Core && i.RequiredEra == 1),
                $"Fresh Era 1 band sees ONLY Era 1 Core items (got {noTourVisible.Count}, zero unrelated tour clutter!)");
            Assert(noTourVisible.Any(i => i.Id == "shop_guitar_obsidian_pulse"),
                "$1 Obsidian Pulse 3D guitar remains visible for Era 1 Core");
            Assert(!noTourVisible.Any(i => i.Id == "shop_tour_hw_seattle_flannel") &&
                   !noTourVisible.Any(i => i.Id == "shop_tour_badge_rb1_hall_of_fame"),
                "Unrelated ActiveOrCompletedTour and CompletedTourOnly gear is hidden");

            var grungeHw = shopCatalog.GetItem("shop_tour_hw_seattle_flannel")!;
            var rb1Trophy = shopCatalog.GetItem("shop_tour_badge_rb1_hall_of_fame")!;
            Assert(!TourProgressionService.PurchaseShopItem(db, engine, freshShopper.Id, 1, grungeHw, out _, out _, freshBand, activeTourTag: null, completedTourTags: null),
                "Purchasing ActiveOrCompletedTour item rejected while band is NOT on 90s_grunge tour");

            // Commit Fresh Band to 90s Grunge -> ActiveOrCompletedTour item immediately appears & becomes purchasable!
            TourProgressionService.CommitBandToTour(db, freshBand.Id, grungeTour);
            freshBand = db.GetBand(freshBand.Id)!;
            var onGrungeVisible = shopCatalog.GetVisibleItemsForBand(
                freshBand,
                completedTourIds: db.GetBandCompletedTourIds(freshBand.Id),
                ownedItemIds: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                activeTourTag: grungeTour.UnlockShopTag);
            Assert(onGrungeVisible.Any(i => i.Id == "shop_tour_hw_seattle_flannel"),
                "90s Grunge exclusive highway immediately visible while touring 90s_grunge");
            Assert(!onGrungeVisible.Any(i => i.Id == "shop_tour_badge_rb1_hall_of_fame"),
                "RB1 trophy badge still hidden while on 90s Grunge tour");
            Assert(TourProgressionService.PurchaseShopItem(db, engine, freshShopper.Id, 1, grungeHw, out _, out _, freshBand, activeTourTag: grungeTour.UnlockShopTag),
                "Purchased 90s Grunge exclusive highway while on active tour!");

            // Commit to RB1 (not yet completed) -> CompletedTourOnly trophy STILL hidden & rejected!
            var rb1Tour = tourCatalog.GetTour("rb1_world_tour")!;
            TourProgressionService.CommitBandToTour(db, freshBand.Id, rb1Tour);
            freshBand = db.GetBand(freshBand.Id)!;
            Assert(!TourProgressionService.PurchaseShopItem(db, engine, freshShopper.Id, 1, rb1Trophy, out _, out _, freshBand, activeTourTag: rb1Tour.UnlockShopTag),
                "CompletedTourOnly trophy rejected while RB1 tour is only active (not yet finished)");

            // Complete RB1 tour -> CompletedTourOnly trophy immediately unlocks & becomes purchasable!
            db.RecordBandTourCompletion(freshBand.Id, "rb1_world_tour", rb1Tour.Name, "Featured", 8, 8, 0, 0, 0, null);
            var afterRb1Done = shopCatalog.GetVisibleItemsForBand(
                db.GetBand(freshBand.Id)!,
                completedTourIds: db.GetBandCompletedTourIds(freshBand.Id),
                ownedItemIds: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { grungeHw.Id },
                activeTourTag: null,
                completedTourTags: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "rb1_world_tour" });
            Assert(afterRb1Done.Any(i => i.Id == "shop_tour_badge_rb1_hall_of_fame"),
                "CompletedTourOnly RB1 trophy badge appears after completing rb1_world_tour");
            Assert(afterRb1Done.Any(i => i.Id == "shop_tour_hw_seattle_flannel"),
                "Previously owned tour-exclusive item stays visible even after switching/finishing tours");
            Assert(TourProgressionService.PurchaseShopItem(db, engine, freshShopper.Id, 1, rb1Trophy, out _, out _, db.GetBand(freshBand.Id)!, activeTourTag: null),
                "Purchased CompletedTourOnly RB1 trophy badge after tour completion!");

            Console.WriteLine($"ValidateAccounts: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }
        finally
        {
            if (File.Exists(tempDb))
            {
                try { File.Delete(tempDb); } catch { }
            }
        }
    }
}
