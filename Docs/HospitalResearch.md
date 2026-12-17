# Real hospitals against ours (2026-12-15)

Asked by the user: look at real hospital and clinic plans, interiors and photos, and compare them with the generator.
Ours is measured over 60 generated hospitals (153 pairs of floors) with the second stairs already in; areas are plan areas.
"DHA" is the Dubai health facility guideline (2019), "HTM" the NHS lift memorandum 08-02 (2016). DHA's smallest levels are
the ones near our size.

## What was missing or different (before the work of 2026-12-16; what came of it — **Built** below)

| | Real | Ours | Verdict |
| --- | --- | --- | --- |
| Way in from the street | Canopy and drop-off, airlock (10–12 m²), lobby (20–30), reception (10–12), two waiting areas (10–20 each), wheelchair bay (4), reception office (12): 102–175 m² in all, lifts in sight of the desk | A lobby of 50–118 m² (mean 84; a few touch no straight outer wall) with a desk and seats, and **no outer door**: `OuterDoors.Exterior` refuses the lobby; the two outer doors are in random rooms | Missing |
| Other ways in | A separate emergency entrance with an ambulance bay, a service door | Two plain outer doors | Missing |
| Lifts | HTM: 2 storeys 1–2 passenger lifts, 3 storeys 3, 4–8 storeys 4, fewer where assessed; trolley/bed lifts in pairs in larger buildings; a single theatre lift is inadvisable | None (only the apartment block has one) | Missing |
| Lift placing | Visitors' lifts open to the public lobby, bed lifts stand behind them and open to the clinical side | — | The model to copy |
| Stairs | At least 2 storey exits per hospital storey, far apart; stairs at the building's ends as well as by the lobby | 2 between every two floors, 23–60 m apart (mean 39) | Done |
| Theatres | 42–55 m², in one suite: reception, pre-op holding, induction (15), scrub, recovery bays (10–12 each), sterile store, staff change | 2 on the top floor, 36–80 m² (mean 58), 14 m apart (up to 33), ordinary rooms between them | Size right, suite missing |
| Consulting and treatment rooms | Consulting 13 m², treatment 10–14, procedure 20, many in a row | `Infirmary` 58 m² on average (up to 174), ~10 a floor | Ours are 3–4 times too big |
| Bedrooms | One bed 18 m², two 28 m² (two the most in new buildings), each with its own WC and shower of 5 m² | `Ward` 47 m² (16–75), no bathroom of its own | No bathrooms |
| Ward floor | Racetrack: bedrooms on the outside, staff rooms in the middle | Streets and blocks, wards on the facade, posts by the corridor | Close; no support core |
| Corridors | Rooms take 60–67 % of a floor, the rest is ways, walls and shafts | 19 % corridors, 9 % stair halls | Close |

## Plans looked at

- [A hospital with theatres and clinics, level 2](https://images.adsttc.com/media/images/5b6e/05e2/f197/cc5a/2c00/0951/large_jpg/21_-_Stanley_Beaman___Sears_-_Level_02_Plan.jpg)
  (Stanley Beaman & Sears): visitors' lifts (green) face the public lounge, bed lifts (red) stand back to back with them and
  face the clinical side; theatres in two rows with the recovery between them and the lifts; stairs at the outer ends.
- [Advocate Illinois Masonic, first floor](https://images.adsttc.com/media/images/5b6e/05d0/f197/cc5a/2c00/0950/large_jpg/37_-_SmithGroupJJR_-_Advocate_Il_Masonic_Ctr_Adv_Care_First_Floor.jpg):
  a drive-up loop, a glazed lobby with the open stair and the lifts in sight, three enclosed stairs on the outer walls.
- [Ground floor by Atelier Michel Rémon](https://images.adsttc.com/media/images/5b6e/07d9/f197/cc5a/2c00/095e/large_jpg/07_-_Atelier_d%E2%80%99architecture_Michel_R%C3%A9mon_-_Ground_Floor_Plan.jpg):
  a hall in the middle of the front, emergencies at another side with their own doors, radiology between the two.
- [Ground floor by Mario Corea](https://images.adsttc.com/media/images/5b6e/08c7/f197/cc5a/2c00/0967/large_jpg/25_-_Mario_Corea_Arquitectura_-__PB.jpg):
  our size of building: an ambulance garage, desks and rows of seats by the entrance, several stair-and-lift cores round a courtyard.
- [Legacy ER](https://images.adsttc.com/media/images/5b6e/0911/f197/cc4b/6200/02a7/large_jpg/36_-_5G_Studio_Collaborative_-_LegacyER_-_Site_Plan_Ground_copy.jpg):
  vestibule → lobby → reception → triage → exam rooms, the numbered order of a small clinic.
- [Birmingham outpatients, ground floor](https://www.uhb.nhs.uk/media/bm5bn3zy/htc-floorplans-ground.pdf): 52 equal consulting
  rooms in rows round four waiting halls, stairs in all four corners and one in the middle.
- [Salisbury, a ward](https://www.salisbury.nhs.uk/FOIdocs/FOI_7084/QuestionNo1/Level%202%20Sector%202%20Durrington%20EP%2002-2023.pdf)
  (page 3): two corridors round a support core, ways out at both ends and through the neighbouring ward.

## Photos looked at

- Reception: one long solid counter facing the door, rows of linked steel seats before it, a screen and a floor directory on
  the wall behind, leaflets, a plant, a water cooler ([Unsplash](https://unsplash.com/s/photos/hospital-reception)).
- Entrance: a canopy over the drop-off, big enough for a vehicle, is what makes the building read as a hospital from the street
  ([Wikimedia Commons](https://commons.wikimedia.org/w/index.php?search=hospital+main+entrance+canopy&title=Special:MediaSearch&type=image)).
- Corridors: hanging signs with an arrow, the department and room numbers; handrails; a glazed bed bay along one side.
- Waiting: a wall-size picture, leaflet racks, wooden doors with a narrow glass strip.

## Built (2026-12-16)

The table above is how the generator was **before** this work. Measured after it, over 60 hospitals:

| | Now |
| --- | --- |
| Way in from the street | The lobby stands on an outer wall with one or two wide main doors (70 % straight on the street, else across a paved forecourt), a canopy over them — slab, glass, portal or fascia — with a lit cross; inside a reception of one or two desks facing the doors, a directory board, a wheelchair (`LobbyPlanner`, `OuterDoors`, `EntrancePorch`, `AnchorPlacer`) |
| Emergency entrance | Two hospitals in five: a door of its own into a treatment room, a red canopy, a drive to the street, an ambulance where the yard has room |
| Lifts | One or two visitors' lifts by the lobby, a bed lift of its own lobby at least 14 m away in hospitals with theatres and ambulances; each landing opens into the corridors on every floor (`LiftPlanner`) |
| Theatres | Up to 3 on the top floor (a small top floor can end with none), chosen as the group that stands closest (still 14 m apart on average, up to 40: the blocks rarely have two such rooms as neighbours), with the suite's changing, sterile store and dirty utility by them |
| Room sizes | Treatment rooms 46 m² on average (were 58), wards 42 (were 47); a dental or eye clinic keeps its rooms bigger (24 m² and 5 m across at the least: its chair or its eye test lane needs that). Still far above a real consulting room's 13 m² |
| Two hospitals are two | `HospitalProfile`: general, acute, surgical, teaching, long-stay or a dental/eye clinic — its rooms, entrances and lifts by it; one of five finishes through the house (`HospitalProfile.FinishOf`) |

Not built: bathrooms of the bedrooms, a bigger cab for the bed lift (it is the same 2.6 × 2.1 m cab), an airlock between the
main doors, consulting rooms of 12–16 m² in rows, a service door.

## Sources

- [DHA, main entrance](https://services.dha.gov.ae/tahpi-app/HealthFacilityGuidelines/Guidelines/FileContent/Preview/DHAHFG/DHA_part_b_main_entrance),
  [operating unit](https://services.dha.gov.ae/tahpi-app/HealthFacilityGuidelines/Guidelines/FileContent/Preview/DHAHFG/DHA_part_b_operating_unit),
  [inpatient unit](https://services.dha.gov.ae/tahpi-app/HealthFacilityGuidelines/Guidelines/FileContent/Preview/DHAHFG/DHA_part_b_inpatient_unit_general),
  [outpatients](https://services.dha.gov.ae/tahpi-app/HealthFacilityGuidelines/Guidelines/FileContent/Preview/DHAHFG/DHA_part_b_outpatients)
- [HTM 08-02, lifts](https://www.england.nhs.uk/wp-content/uploads/2021/05/Lifts.pdf)
- [Scottish technical handbook, annex 2.B, hospitals](https://www.gov.scot/publications/building-standards-technical-handbook-2022-non-domestic/2-fire/annex-2-b-additional-guidance-hospitals/) (from search summaries)
- [ArchDaily, 50 hospital floor plans](https://www.archdaily.com/900366/hospitals-and-health-centers-50-floor-plan-examples)
