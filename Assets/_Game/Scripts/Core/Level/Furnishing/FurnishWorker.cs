using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A part of the furnisher: works on the one <see cref="FurnishSite"/> of the house being furnished, with shortcuts to
    /// its state and to the other parts, and the random draws every part makes from the site's one stream (in the order
    /// the parts are called: the furniture stays the same for a seed).
    /// </summary>
    internal abstract class FurnishWorker
    {
        protected readonly FurnishSite Site;

        protected FurnishWorker(FurnishSite site) { Site = site; }

        protected LevelLayout Layout => Site.Layout;
        protected HousePlan Plan => Site.Plan;
        protected System.Random Rng => Site.Rng;
        protected RectGrid[] Taken => Site.Taken;
        protected RectGrid[] KeepClear => Site.KeepClear;
        protected RectGrid[] Solid => Site.Solid;
        protected RectGrid[] Windows { get => Site.Windows; set => Site.Windows = value; }
        protected Dictionary<PropKind, int> RoomCounts => Site.RoomCounts;
        protected int CapScale { get => Site.CapScale; set => Site.CapScale = value; }
        protected bool HasPrinter { get => Site.HasPrinter; set => Site.HasPrinter = value; }
        protected bool HasFridge { get => Site.HasFridge; set => Site.HasFridge = value; }
        protected bool HasTable { get => Site.HasTable; set => Site.HasTable = value; }
        protected int TableTries { get => Site.TableTries; set => Site.TableTries = value; }
        protected MorgueLayout MorgueKind { get => Site.MorgueKind; set => Site.MorgueKind = value; }
        protected int MorgueTables { get => Site.MorgueTables; set => Site.MorgueTables = value; }
        protected PharmacyLayout PharmacyKind { get => Site.PharmacyKind; set => Site.PharmacyKind = value; }
        protected bool PharmacyWood { get => Site.PharmacyWood; set => Site.PharmacyWood = value; }
        protected int PharmacyRows { get => Site.PharmacyRows; set => Site.PharmacyRows = value; }
        protected IcuLayout IcuKind { get => Site.IcuKind; set => Site.IcuKind = value; }
        protected bool IcuStation { get => Site.IcuStation; set => Site.IcuStation = value; }
        protected ArchiveLayout ArchiveKind { get => Site.ArchiveKind; set => Site.ArchiveKind = value; }
        protected LabLayout LabKind { get => Site.LabKind; set => Site.LabKind = value; }
        protected Practice CurrentPractice { get => Site.CurrentPractice; set => Site.CurrentPractice = value; }
        protected RoomPost Post { get => Site.Post; set => Site.Post = value; }
        protected TreatmentKind Treatment { get => Site.Treatment; set => Site.Treatment = value; }
        protected ClinicLounge Lounge { get => Site.Lounge; set => Site.Lounge = value; }
        protected bool GeneratorPlaced { get => Site.GeneratorPlaced; set => Site.GeneratorPlaced = value; }
        protected bool BaysUnderWindows { get => Site.BaysUnderWindows; set => Site.BaysUnderWindows = value; }
        protected bool BareIsland { get => Site.BareIsland; set => Site.BareIsland = value; }
        protected bool LabRowsPlaced { get => Site.LabRowsPlaced; set => Site.LabRowsPlaced = value; }
        protected int GroupCount { get => Site.GroupCount; set => Site.GroupCount = value; }
        protected List<Rect> CommitRects => Site.CommitRects;
        protected bool[] WalkFree { get => Site.WalkFree; set => Site.WalkFree = value; }
        protected int[] WalkOwner { get => Site.WalkOwner; set => Site.WalkOwner = value; }
        protected List<int> GroupOf => Site.GroupOf;
        protected List<int> ItemGroup => Site.ItemGroup;
        protected Dictionary<int, (Vector3 under, Vector3 side)> Climbs => Site.Climbs;

        protected RoomInside Inside => Site.Inside;
        protected PiecePlacer Placer => Site.Placer;
        protected OpeningSpace Openings => Site.Openings;
        protected WalkGuard Walker => Site.Walker;
        protected WallFurnisher WallFill => Site.WallFill;
        protected CornerFurnisher CornerFill => Site.CornerFill;
        protected ClimbPlacer Climber => Site.Climber;
        protected AnchorPlacer Anchors => Site.Anchors;
        protected IslandPlacer IslandFill => Site.IslandFill;
        protected RoomFurnisher RoomFill => Site.RoomFill;
        protected FurnitureZoner Zoner => Site.Zoner;

        /// <summary>What a room of this type holds (its set: <see cref="FurnishingBook"/>); null: nothing.</summary>
        protected RoomFurnishing FurnishingOf(PlanRoom room) => Site.Furnishings.For(room, Clinic, Specialty);

        /// <summary>The house is a hospital: its labs and offices take the clinic's furniture.</summary>
        protected bool Clinic => Layout.PlanKind == HouseKind.Hospital;

        /// <summary>What the hospital is (<see cref="ClinicRooms.SpecialtyOf"/>); any other house: <see cref="HospitalSpecialty.General"/>.</summary>
        internal HospitalSpecialty Specialty => Clinic ? Site.SpecialtyBySeed : HospitalSpecialty.General;

        /// <summary>The house is a dental clinic: its treatment rooms are dental surgeries, its reception a practice's.</summary>
        protected bool Dental => Specialty == HospitalSpecialty.Dental;

        /// <summary>The house is a general hospital: its treatment rooms are examination, procedure and infusion rooms.</summary>
        protected bool General => Clinic && Specialty == HospitalSpecialty.General;

        /// <summary>The house is an eye clinic: its treatment rooms are examination lanes, its reception an optician's.</summary>
        protected bool Eye => Specialty == HospitalSpecialty.Eye;

        /// <summary>How many of this kind the room being furnished has.</summary>
        protected int Has(PropKind k) => RoomCounts.TryGetValue(k, out int n) ? n : 0;

        protected void Keep(int floor, Vector3 a, Vector3 b) => Site.Keep(floor, a, b);
        protected float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        protected bool Chance(double p) => Rng.NextDouble() < p;
    }
}
