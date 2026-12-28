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

            // 9. Milestone 4 & Classic RB/GH Tour Catalog: 5 Campaigns, RequiredSong Normalization, Stock Song Exclusion
            string tourPath = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets\tours\core_tour.json";
            string shopPath = @"C:\Dev\YARG-RealGuitar\Assets\StreamingAssets\shop_catalog.json";
            string rbGhTracksPath = @"C:\Users\tycox\.gemini\antigravity\brain\59782285-cc48-4788-9593-e4c39dc2571e\scratch\rb_gh_tracks.json";
            Assert(File.Exists(tourPath) && File.Exists(shopPath), "core_tour.json and shop_catalog.json exist");

            var tourCatalog = TourCatalog.LoadFromFileOrDefault(tourPath);
            Assert(tourCatalog.Gigs.Count == 33, $"Loaded 33 Classic Tour Gigs (got {tourCatalog.Gigs.Count})");
            Assert(tourCatalog.Gigs.Select(g => g.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 33,
                "All 33 Tour Gig IDs are unique");
            Assert(tourCatalog.GetWagerGigs().Count == 3, "3 Promoter Wager Gigs loaded");

            var campaigns = tourCatalog.GetCampaigns(includeWagers: false);
            Assert(campaigns.Count == 4, $"Loaded 4 classic game campaigns (RB1/RB2/RB3/GH3, got {campaigns.Count})");
            Assert(tourCatalog.GetGigsForCampaign("rb1_world_tour").Count == 8, "RB1 World Tour has 8 gigs");
            Assert(tourCatalog.GetGigsForCampaign("rb2_tour").Count == 7, "RB2 Tour Challenge has 7 gigs");
            Assert(tourCatalog.GetGigsForCampaign("rb3_tour").Count == 7, "RB3 Road Challenges has 7 gigs");
            Assert(tourCatalog.GetGigsForCampaign("gh3_career").Count == 8, "GH3 Legends of Rock has 8 tiers");

            // YARG stock song detection tests
            Assert(TourSlotMatcher.IsYargStockSong("yarg"), "yarg detected as stock song");
            Assert(TourSlotMatcher.IsYargStockSong("yargdlc"), "yargdlc detected as stock song");
            Assert(TourSlotMatcher.IsYargStockSong("YARN"), "YARN detected as stock song (case-insensitive)");
            Assert(!TourSlotMatcher.IsYargStockSong("rb1") && !TourSlotMatcher.IsYargStockSong("gh3") && !TourSlotMatcher.IsYargStockSong(""),
                "RB1/GH3/empty are NOT stock songs");

            var shopCatalog = ShopCatalog.LoadFromFileOrDefault(shopPath);
            Assert(shopCatalog.Items.Count == 20, $"Loaded 20 Gear Shop items (got {shopCatalog.Items.Count})");
            Assert(shopCatalog.Items.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 20,
                "All 20 Shop Item IDs are unique");
            Assert(shopCatalog.GetAllShopBadges().Count == 6, $"Shop defines 6 equipable badges (got {shopCatalog.GetAllShopBadges().Count})");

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
            Assert(era4Prestige.GetDeterministicPresetGuid() == era4Prestige.GetDeterministicPresetGuid() &&
                   era4Prestige.GetDeterministicPresetGuid() != Guid.Empty,
                "Shop items generate deterministic preset GUIDs");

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
