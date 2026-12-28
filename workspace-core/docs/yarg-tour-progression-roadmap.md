# YARG Ultimate Progression, Achievements & Tour Mode — Master Plan

> [!NOTE]
> This is the master architecture and build-order plan for turning our custom `Ty-lerCox/YARG` fork into a full Rock Band–caliber progression experience that unifies **plastic instruments**, **Real Guitar / real instruments**, **couch co-op accounts**, **classic achievements & badges**, **Era-based dynamic Tour Mode**, and **commemorative 1-of-1 AI-forged gear**.

---

## 1. Core Design Pillars

1. **Persistent Identity Without Breaking Controller Rigs**
   - `YargProfile` (`profiles.json`) stays untouched as the **Instrument Rig** (bindings, calibration, highway speed, audio input).
   - `PlayerAccount` (`accounts.db`) sits cleanly above it: **many instrument profiles → one human account**, with **1-click couch co-op session swapping** and **dual-wielding** (e.g., Real Guitar + Vocals on one account at once).
2. **Accounts vs. Bands (Co-op First)**
   - **Player Accounts** own personal Cash, Lifetime Stats, Achievements, Equipped Badges, and Personal Gear Inventory.
   - **Bands** own the Tour Map, Fans, Current Era, Unlocked Venues/Cities, and Gig History — so friends can join or drop out on the couch with their own account (or Guest) without corrupting personal stats or tour progress.
3. **Split Career Under One Band Roof ("Arena Tour" vs. "Session Pro")**
   - **Arena Track (Plastic / Showmanship):** Driven by score, Star Power multipliers, crowd hype, and band unisons → unlocks bold arcade finishes, stage effects, and wild fantasy gear.
   - **Session Pro Track (Real Instruments / Virtuoso):** Driven by accuracy, difficulty mastery, Real Guitar/Bass milestones, and clean execution → unlocks Custom Shop vintage finishes, studio venues, and virtuoso badges.
   - Neither track trivializes the other, and single-instrument players can 100% their own mastery track without hitting a hardware paywall.
4. **Era Progression Without Option Paralysis (or Tedious Tunings)**
   - Players progress through 4 musical eras (Garage/Analog → Club Circuit → Arena Rock → Stadium/Futuristic), unlocking aesthetics, venues, transport, and gear tiers gradually.
   - Eras focus strictly on vibe, venues, and gear — **never** tedious forced tunings (runtime Key Shift + Smart Capo Subtraction keep real instruments effortless).
5. **Two-Tier Unlimited-Song Tours (No Missing-Song Wall)**
   - Core story campaign anchors on **YARG's Official Setlist (86 free full-band songs) + free YARC DLC** so every player has a consistent, playable campaign out of the box.
   - Custom-library gigs use **Dynamic Slot Rules** (`genre`, `year/era`, `intensity`, `playCount == 0` Blind Auditions), **Hybrid Gigs** (default: 2 game-picked + 1 Player's Choice, with 1 Reroll), and **fallback substitution** when a shareable tour manifest references a song not installed locally.
6. **Earned AI Loot & Pure Leaderboards**
   - **Micro-rewards** (every ~15 min gig): Cash, Fans, Achievement progress, static shop cosmetics.
   - **Macro-rewards** (every ~3–4 gigs / Venue Headliner / Era Boss): Venue/Era unlock + **1-of-1 AI-Forged Signature Gear** seeded by the exact songs, genres, album palette, and performance of that gig.
   - Any light RPG perks on signature gear apply **strictly to Tour Mode economy/crowd modifiers** — never to competitive Quickplay scoring or leaderboards.
7. **Upstream-Merge-Safe Engineering**
   - All progression data lives in sidecar `accounts.db` (separate from `scores.db`) and `Assets/Script/Accounts/` + `Assets/Script/Tour/`, minimizing surface area in upstream YARG scenes and scripts.

---

## 2. Recommended Build Order

```mermaid
flowchart LR
    M1["M1: Accounts, Wallet & 41 Achievements (In Progress)"] --> M2["M2: Anti-Cheese Guards & Equipped Flex Badges"]
    M2 --> M3["M3: Bands & Split Career Tracks (Arena vs Session Pro)"]
    M3 --> M4["M4: MVP Era Tour Mode & Dynamic Gig Contracts"]
    M4 --> M5["M5: Gear Shop, Cosmetics & Wager Cash Sinks"]
    M5 --> M6["M6: 1-of-1 AI-Forged Signature Gear & Trophy Wall"]
```

| Milestone | Scope | Player-Visible Payoff | Estimated Effort |
| :--- | :--- | :--- | :--- |
| **M1** | Player Accounts (`accounts.db`), Wallet/Ledger, 41 Achievements, Overshell Switcher & Achievements/Wallet Dialog | Switch accounts per seat, dual-wield, earn cash & pop Rock Band achievements after every song | **Shipping now** |
| **M2** | Anti-cheese guards, Achievement Gear Drops, Equipped Flex Badges, Per-Instrument Mastery View | Cheat-proof mastery trophies, visible FC/Real Guitar badge on your card/highway, mastery % per instrument | Small (1 session) |
| **M3** | `Bands` + `BandMembers` schema, Split Career Ranks (*Arena* vs. *Session Pro*), Active Band Inputs Filter | Create/select co-op Bands, track Plastic vs. Real Instrument career ranks separately, filter songs to active band inputs | Medium (1–2 sessions) |
| **M4** | MVP Era Tour Mode (4 Eras, 1–5 song gigs, Dynamic Slot Rules, Hybrid Gigs, Gig Modifiers, 3-Currency loop) | Full 15-minute Rock Band–style tour loop working across Official Setlist and unlimited custom libraries | Large (2–3 sessions) |
| **M5** | Gear Shop, Equipable Highway/Fret/Theme/Stage Unlocks, Prestige Gold Gear, Promoter Wager Gigs | Spend cash on cosmetics & prestige items; risk buy-ins on high-stakes Wager Gigs for massive Fans/Forge Tokens | Medium (1–2 sessions) |
| **M6** | Commemorative 1-of-1 AI Signature Gear Pipeline, Light Tour-Only Perks, Trophy Wall | Beat a Venue Headliner to forge a 1-of-1 guitar/kit inspired by the exact songs you played, with full provenance | Medium–Large (2 sessions) |

---

## 3. Milestone Breakdown & Technical Specs

### Milestone 1 — Player Accounts, Currency Wallet & 41 Achievements *(Shipped — `0617b07e`)*
- **Database (`accounts.db`):** `PlayerAccounts`, `AccountProfileLinks`, `CurrencyLedger`, `AccountSongCompletions` (with `RunId` dual-wield deduplication), `AccountAchievements`, `AccountUnlocks`.
- **Economy:** Difficulty (`0.5×`–`1.85×`) × Stars (`$10`–`$400`) × FC (`+25%`) × Real Guitar (`+10%`) × Band (`+15%`/extra human), `+50%` dual-wield bonus, `100%` fresh/improved stars vs. `60%` repeat play.
- **Achievements (`Assets/StreamingAssets/achievements.json`):** 41 generic Rock Band 1–4 + Real Guitar achievements across 7 categories with multi-pass evaluation (achievement cash immediately counts toward *Making Bank* / *High Roller*).
- **UI:** Overshell `Account` row on Song Select & Everywhere Settings, 1-click couch co-op override + `Set as Default`, native `DialogManager` Create/Rename/Achievements/Wallet Ledger dialogs, and post-song `ToastManager.ToastSuccess` popups.

---

### Milestone 2 — Achievement Gear/Badge Drops, Equipped Flex Badges & Per-Instrument Mastery View *(Shipped)*
> [!NOTE]
> Duration/note-count anti-cheese floors are skipped per your preference; existing baseline guards (bots, `< 1.0x` speed, Practice, replays, mid-song `UnfailSong` invalidation) remain active.

1. **Cheese-Proofing Rules (`AccountSongRunContext` + `AchievementDefinition`):**
   - Pass `SongLengthSeconds`, `TotalNotes`, `UsesDefaultEnginePreset`, and `IsVerifiedOfficialChart` from `GameManager.RecordAccountProgression()`.
   - Add optional JSON fields on `AchievementDefinition`:
     - `MinSongSeconds` (e.g., `60`–`90`s for FC, Gold Star, Streak, and Expert Mastery achievements)
     - `MinNotes` (e.g., `50`+ notes on instrument tracks; `20`+ phrases on Vocals)
     - `RequireStandardEngine` (`true` for Expert FC & Real Virtuoso tiers so custom ultra-wide hit-window presets can't cheese trophies)
     - `RequireVerifiedChart` (reserved for optional endgame prestige trophies)
2. **Achievement-Granted Item Drops:**
   - Add optional `RewardUnlockCategory` + `RewardUnlockItemId` + `RewardUnlockName` to `AchievementDefinition`.
   - When unlocked, automatically insert into `AccountUnlocks` (`CostPaid = 0`) and mention the dropped badge/item in the unlock toast.
3. **Equipable Flex Badges (`EquippedBadgeId`):**
   - Add `EquippedBadgeId` column on `PlayerAccounts` (additive SQLite migration).
   - Add `Badge` picker inside Overshell → `Account` → `Equip Badge` (choosing from earned badges like `[EXPERT FC]`, `[REAL VIRTUOSO]`, `[SOLID GOLD]`, `[CORE-4]`).
   - Display the equipped badge tag cleanly on the Overshell card, Score Screen card, and Gameplay player nameplate.
4. **Per-Instrument Mastery View (No Hardware Paywall):**
   - Group the Achievements viewer by filterable tabs/sections: **Summary**, **Guitar**, **Bass**, **Drums**, **Vocals**, **Keys**, **Real Guitar**, **Band & Co-op**, **Multi-Instrument Meta**.
   - Show per-track completion % (e.g., `Real Guitar Mastery: 100%`, `Guitar Mastery: 75%`) alongside overall account completion.

---

### Milestone 3 — Band Entity Architecture, Split Career Tracks & Active Band Filter *(Shipped)*
1. **Band Schema (`accounts.db` additive tables):**
   - `Bands` (`Id`, `BandName`, `CurrentEra`, `TransportTier`, `TotalFans`, `ArenaXp`, `SessionProXp`, `CreatedAt`, `LastPlayedAt`)
   - `BandMembers` (`BandId`, `AccountId`, `RoleLabel`, `JoinedAt`) — many-to-many so a player can belong to both their Solo Band and a Friday-Night Co-op Band.
   - `BandGigHistory` (`Id`, `BandId`, `GigId`, `Era`, `VenueId`, `TrackMode`, `AverageStars`, `FansEarned`, `CashEarned`, `CompletedAt`)
   - Active Band selector in Overshell / Tour hub (auto-creates a default Band on first entry).
2. **Split Career Tracks (*Arena Tour* vs. *Session Pro*):**
   - **Arena Track (Plastic Instruments):** Earns Arena XP & Hype from score, Star Power usage, Band Multipliers, and Unison Phrases.
   - **Session Pro Track (Real Guitar / Real Bass / future Real Instruments):** Earns Session Mastery XP from accuracy tiers (`90% / 95% / 98% / FC`), progressive difficulty climbs (`Beginner → Expert`), and clean streak milestones.
   - Both tracks feed the shared Band's Fans & Era unlocks while keeping separate milestone ladders and reward pools.
3. **Active Band Inputs Filter (Quickplay + Tour Library Hygiene):**
   - Upgrade Song Select filtering so a single toggle filters the library strictly to songs playable by **every currently seated active instrument** (including `ProGuitar` / Real Guitar arrangements and Harmony vs. Solo vocal parts), with a live match counter.

---

### Milestone 4 — MVP Era Tour Mode & Dynamic Gig Contracts *(Shipped)*
1. **The 4-Era Progression Arc (15-Minute Core Loop):**
   - **Era 1 — Analog & Garage (`0+ Fans`):** Dive bars & basement shows. 1–2 song gigs (~4–8 min). Instant onboarding loop:
     - *Gig 1: Open Mic Night* (1 warm-up song → `$150`, `+50 Fans`, pops *First Gig*).
     - *Gig 2: Local Support Slot* (2 songs: 1 themed + 1 Player's Choice → unlocks Gear Shop).
     - *Gig 3: Friday Night Headliner* (3 songs + 4-star average condition → clears venue, unlocks Era 2 & first Signature Reward).
   - **Era 2 — Club & Indie Circuit (`500+ Fans`, Van):** Regional clubs. 3-song Hybrid Gigs (~12–15 min). Introduces Gig Modifiers and Blind Auditions.
   - **Era 3 — Arena & Festival Rock (`2,500+ Fans`, Tour Bus):** Multi-city arenas. 3–4 song gigs (~15–20 min). Introduces Label Scout showcases & Wager Gigs.
   - **Era 4 — Stadium & Future Legends (`10,000+ Fans`, Private Jet):** World stadiums & futuristic stages. 4–5 song marathons + Endless Setlist prestige challenges.
2. **Two-Tier Song Matching Engine:**
   - **Core Campaign Manifests:** Built around YARG's Official Setlist + free YARC DLC packs (shipped as editable JSON in `StreamingAssets/tours/`).
   - **Dynamic Slot Rules:** Each gig slot can specify:
     - `FixedSong` (specific song hash/title with automatic fallback rule if missing locally)
     - `MetadataRule` (`genre`, `yearMin..yearMax`, `difficultyTierMin..Max`, `maxLengthSec`, `requireRealGuitar`)
     - `BlindAudition` (auto-picks a local song with `0` prior plays on the active accounts for `+50%` bonus Cash & Fans)
     - `PlayerChoice` (player picks from their library, filtered by active band inputs)
   - **Hybrid Default + Reroll:** Standard 3-song gigs default to `2 rule-picked + 1 Player's Choice`, with **1 free Reroll** per gig before committing.
3. **Gig Modifiers & Conditions:**
   - *Rowdy Crowd:* Fail meter drains 1.5× faster (`+30%` Fans & Cash).
   - *Label Scout in the Audience:* Maintain ≥ 95% accuracy or ≥ 4-star band average to unlock next city / bonus payout.
   - *No Safety Net:* No Fail disabled for the set (`+40%` Cash & Fans).
   - *Session Pro Accuracy Gate:* Real Guitar/Bass ≥ 90% / 95% accuracy target.
4. **Setlist Execution Hook:**
   - Committing a Tour Gig populates YARG's existing `Setlist` queue with the rolled songs, tracks aggregate gig stats across all songs in the set, and presents a **Gig Complete Summary** (Stars, Fans, Cash, Era/Venue Unlock, Signature Loot trigger) when the final song finishes.

---

### Milestone 5 — Gear Shop, Cosmetics & Endgame Cash Sinks *(Shipped)*
1. **Static Gear Catalog (`StreamingAssets/shop_catalog.json`):**
   - Era-gated so the shop stays crisp and exciting as you advance (no 1,000-item wall on Day 1).
   - **Categories:** Highway Themes / Textures, Fret & Gem Color Profiles, Overshell Nameplate Borders, Equipable Badges/Pins, Venue Lighting & Pyro Presets, Prestige Instruments (e.g., *Solid Gold Guitar*, *Platinum Mic*, *Studio Vintage Kit*).
2. **Real Visual Application:**
   - Purchased themes/color profiles register cleanly into YARG's existing `CustomContentManager` / `ColorProfile` / `HighwayPreset` / `ThemePreset` pipeline so equipping an item in your Account Locker immediately changes how your highway and card look in gameplay!
3. **Endgame Repeatable Cash Sinks:**
   - **Promoter Wager Gigs:** Pay a high cash buy-in (`$2,000`–`$10,000`) to attempt a high-modifier 3–5 song showcase. Pass → massive Fan burst + **1-of-1 AI Forge Token**; Fail → lose buy-in.
   - **Stage & Venue Upgrades:** Permanent cosmetic stage pyro, lighting rigs, and studio backdrops unlocked per Era.

---

### Milestone 6 — Commemorative 1-of-1 AI-Forged Signature Gear & Trophy Wall *(On Hold Pending M4+M5 Testing)*
1. **Macro Boss-Loot Trigger Cadence:**
   - Forging triggers ONLY on **Venue Headliner / Era Boss clears** (~every 3–4 gigs / ~1 hour) or when spending a **Wager Forge Token**.
2. **Gig-Seeded Forging Context:**
   - Captures: Band Name, Era, Venue, Track (`Arena` vs. `Session Pro`), exact Setlist (titles, artists, genres, years, album art dominant colors), average Stars/Accuracy/FC status, and dominant instrument played.
   - Generates a persistent 1-of-1 item stored in `accounts.db` (`ForgedItems` table) + local texture/card PNG under `%LOCALAPPDATA%Low\YARC\YARG\dev\forged\`:
     - Unique procedurally/AI-titled name & lore inscription (e.g., *"The '95 Basement Burnout — Forged at Velvet Dive after a 5-Star Real Guitar Headliner"*).
     - Custom generated visual art card + matching highway texture / color palette applied natively in YARG.
     - **Light Tour-Only Perks** (1–2 rolled perks capped strictly to Tour Mode): e.g., `+15% Cash on 90s Rock`, `+10% Fans on Real Guitar`, `15% Slower Crowd Drain on Wager Gigs`. **Zero effect on Quickplay notes, hit windows, or leaderboard scores.**
3. **Trophy Wall:**
   - Inspect any 1-of-1 Signature Instrument on your account: artwork, forge date, Band & setlist provenance, equipped status, and Tour perks.

---

## 4. Database Evolution Blueprint (`accounts.db`)

All migrations are **additive-only** (`CREATE TABLE IF NOT EXISTS` / `ALTER TABLE ADD COLUMN` guarded by PRAGMA table_info checks) so existing saves never wipe:

| Table | Introduced | Owner / Purpose |
| :--- | :--- | :--- |
| `PlayerAccounts` | **M1** (+`EquippedBadgeId` in **M2**) | Personal identity, Cash balance, Lifetime earned, Equipped badge |
| `AccountProfileLinks` | **M1** | Many `YargProfile.Id` rigs → default `PlayerAccount.Id` |
| `CurrencyLedger` | **M1** | Append-only Cash audit trail (Song, Achievement, Shop, Wager) |
| `AccountSongCompletions` | **M1** (+`SongLengthSec`, `TotalNotes`, `TrackMode` in **M2/M3**) | Cross-instrument play history deduplicated by `RunId` |
| `AccountAchievements` | **M1** | Unique `(AccountId, AchievementId)` unlocks & timestamps |
| `AccountUnlocks` | **M1** | Owned cosmetics, badges, prestige gear, and achievement drops |
| `Bands` / `BandMembers` | **M3** | Co-op Band identity, Fans, Era, Transport tier, Arena vs. Session Pro XP |
| `BandGigHistory` / `BandVenueProgress` | **M4** | Unlocked cities/venues, completed gigs, stars/modifiers earned |
| `ForgedItems` | **M6** | 1-of-1 AI-forged signature gear metadata, art path, provenance, Tour perks |

---

## 5. Risk Guardrails & Open Decisions to Confirm Before M2

- **Upstream Sync Safety:** Every new subsystem lives under `Assets/Script/Accounts/` and `Assets/Script/Tour/`, keeping upstream `YARC-Official/YARG:dev` merges minimal and conflict-free.
- **Leaderboard Integrity:** Anti-cheese guards (M2) + Tour-only perks (M6) guarantee Quickplay scores and leaderboards remain 100% pure.
- **Cloud-Sync Ready:** Every Account, Band, Run, and Forged Item uses globally unique `Guid` primary keys + append-only event/ledger records so optional cloud backup/sync can be added later with zero schema redesign.

### Locked-In Decisions
1. **Anti-cheese minimums (M2):** **Skipped for now** — existing baseline guards (bots, `< 1.0x` speed, Practice, replays, mid-song `UnfailSong` invalidation) are sufficient without adding chart duration/note-count floors.
2. **Tour Mode song pool (M4):** **Blend Official Setlist + custom songs via dynamic slot rules** so both official tracks and custom-charted favorites (*Wonderwall*, *Yesterday*, *Ain't No Reason*) appear in Era 1–2 gigs immediately.
3. **1-of-1 AI Gear backend (M6):** **Gemini image generation API** (fast, lightweight, no local model loading overhead).
