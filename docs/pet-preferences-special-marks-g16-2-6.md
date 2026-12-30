# G.16 and 2.6 · Favorite toys and Special Marks

## Tag in the current game

The controlled garden check passed all 12 assertions on the starting revision and again after these changes. It exercises autonomous invitation and acceptance through the ordinary activity coordinator, plus pursuit, a role swap, pickup and scene exit. A 1,800-second simulation on seed 1450 with three acquainted Pets produced no Tag starts. That measures one garden configuration and seed.

To check the ordinary game path separately, I started the game with an isolated copy containing nine acquainted residents. The fixture set high Energy, SocialNeed and Fullness and placed the residents close together. No code touched the action slots or started a session. The live editor showed pet-0-2 chasing pet-0-3 at 20.8 seconds. Both later reported Time up at 28.0 seconds with zero touches. Tag still works. Starts can be sparse in smaller gardens, where acquainted Pets also need to be close, visible, available and ready to play. No Tag settings changed.

## Favorite toys

The fixed favorite is still FavoriteToy, with PreferredToy resolving older empty values using LikesToyCars. FavoriteInstrument stays separate. Building Blocks now survives save validation and can be selected through the existing Toys editor. Previous saves require no migration. The existing LearnedPreferences editor still adjusts acquired biases independently of fixed favorites.

Every eligible toy at the point of choice receives a chance. The existing picker weights distance, item family, fixed favorite and learned experience. Toy family weights also take personality and current mood into account. Existing availability, needs, competing actions and music cooldowns still govern whether play can begin. The garden activity adapter consults the toys supplied by the active location. This adds no toys to locations without them.

Completed play still credits the existing LearnedPreferences receipt. The same completion applies a 20-second active-time pause for that Pet and toy type, across copies of the toy. The check is shared between counting available targets and choosing one. It also applies to the second participant after successful shared ball play. The ordinary after-play activity pause and needs priorities still apply.

In 500 matched real chooser draws for each favorite, Toy Car was chosen 409 times by the Pet that favored it and 87 times by the Pet that favored Rattle. Both toys were chosen in both batches. A reserved favorite was rejected. After completion the favorite was excluded until the repeat interval elapsed. The longer toy-autonomy scene ran 1,800 simulated seconds on seed 172 with zero route failures and zero repeated thinking.

## Special Marks

Each Pet saves its own receipts. The catalog supplies the category, title and description from a stable type ID. The receipt stores when it was earned on the Pet's active-life clock, the circumstances, and optional related Pet, character and event or mission identifiers. The award method validates the record and makes a repeat grant harmless. Loading collapses duplicate receipts and preserves the first. Unknown saved type IDs remain available as receipts if the catalog does not currently define them.

Close Friendship is the only catalog entry. It is keyed to a specific second Pet by persistent ID. The example is issued explicitly by the test fixture. There is no automatic trigger, gameplay bonus or change to social scores, memory or skills.

The in-game Pet card and the editor's Experience tab have a Special Marks view. The scene test awarded a mark, refused a replay, edited the favorite via the existing editor bridge, then saved, reloaded and moved from Mori Garden to Coastal Cove. The favorite and linked mark were both present in the destination.

[In-game Special Marks](images/g16/special-marks.png) · [Editor Special Marks](images/g16/editor-special-marks.png) · [Favorite toy editor](images/g16/editor-favorite-toy.png)

## Reproduction

Use a separate MORI_TEST_DIRECTORY under artifacts. Set MORI_PREFERENCES_INPUT to a copied save with at least one hatched resident, then launch the Godot Mono executable with --path . -- --pet-preferences-check. The graphics run writes special-marks.png and publishes the roster for the editor. The test issues the sample receipt only in that isolated profile.

## Acceptance

- Godot Mono build finished with no errors. C# passed 3,393 checks and the Python editor suites passed 42.
- The graphics test --pet-preferences-check passed all nine assertions. The real editor connected to another isolated running copy and displayed both the saved Building Blocks favorite and the linked Close Friendship mark.
- All 15 scene regression modes passed with the repeat of blocks-check. The first blocks run exposed a fixture that stepped the blocks without advancing the Pet's active-life clock before trying to start another session. The fixture now advances that clock through the new repeat interval. Its pickup, release and no-credit assertions are unchanged.
- The scene logs also reported audio import errors for garden-night.ogg and Godot resource cleanup warnings. The affected regression modes returned success. Audio assets and loading code were outside this change.
- The original pet.json and pet.json.bak retained SHA-256 BA64ABA91296B723DAF8423D6CC57625AABE0D20E9C0538BEEE07A3C12B6795A. The shared input fixture retained 0B64BFBBC378557856D2A4BFB7FAC5CB2FA7645A56A9987BCFB429EDE8A91373.
