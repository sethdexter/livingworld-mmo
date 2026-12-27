# New models, 27 December (kit and figures)
Files: assets/v1/kit (kit.json, gltf, textures), assets/v1/figures_v3 (jointed), figures_v2 (same clip names, no joints).
Nothing existing was renamed or removed. A figure was posed on most of the new use spots in Godot 4.7.2; none of it has been tried in the game.

## Daily life
- Human clips on the ground: sit_ground, eat_ground, talk_ground, warm_hands (root at ground level, no sinking needed); warm_hands_squat, stir_squat.
- On a 0.45 m seat: eat, drink, talk_seated, warm_hands_seated. Standing: talk, stir (pot at 0.9 m), play (child).
- Props: fire_open (burning), fire_embers, fire_cooking (pot on three poles), spit_roast (same origin as fire_open), log_seat, firewood_stack, bucket_water, washtub, bowl_stew, bread_loaf, mug_ale, table_laid.
- Flames are a glowing material named 'flame', so it can flicker. Places round each fire are in use_spots. Scene: village_green_fire.

## Coaches
- coach_open: bed 1.0 m, benches 1.45 m; use spots driver, six passengers, board, load, horse. coach_load_goods shares its origin and lies over the two rear benches.
- coach_stop, parcel_wrapped, parcel_stack, letter_sealed, mail_satchel (letter bag), trunk_travel. Figure coachman, clip drive. Scene coach_yard.

## Farming
- Plans cattle_shed (3 stalls), cattle_shed_small (2), open fronted. stall_divider, manger_hay, straw_bedding (each with a beast spot).
- dung_heap, dung_heap_small, dung_barrow, field_stubble, sheaf_single, milk_churn, milking_stool, tool_dungfork, tool_sickle, tool_scythe, tool_flail. Clips reap, scythe, plough, flail, milk.

## Law and robbers
- Plan jail (two barred cells); pieces wall_stone_window_barred, partition_bars, partition_bars_door, door_bars; stocks, wanted_board, shackles_wall, straw_pallet, jail_keys.
- Figures robber, robber_blade, jailer; clips threaten, hands_up, locked. shelter_branches, lookout_tree, roadblock_logs, stash_hidden, tool_cudgel. Scene robber_hideout.

## Market lane (look of odyssues' two pictures)
<c> is teal, red or bluegrey.
- Walls: wall_blacktimber, _window, _door, _bay_<c>; wall_shopfront_bow_<c>; wall_shop_door_<c>; jetty_carved_<c> goes where beam_oak goes.
- Black timber: post_black_oak, beam_black_oak, gable_blacktimber, gable_blacktimber_block, roof_ridge_black, brace_black_knee. Code that matches post_oak or beam_oak should treat these the same way.
- roof_lead_spire, walkway_raised_plank, walkway_covered_slate, canopy_lead, lamp_bracket, niche_figure, paving_flagstone, steps_stone, railing_iron, sign_<boot|loaf|cup|key|shears|hammer|book|fish>.
- Props lane_arch_planted, goods_fruit, goods_cloth, goods_pots, goods_books, goods_cages.
- Plans lane_shop, lane_shop_gallery, lane_house_arcade, lane_house_narrow, lane_gable_house, lane_gable_narrow, lane_corner_turret, lane_bridge_room (upper storey only, spans a 4 m lane, a door at each end). Scene market_lane.
- Placing: houses wall to wall with no gap, some plots only 2 or 4 m wide and deep; lanes about 4 m across; fronts overhang up to 0.6 m, walkways up to 2 m; a raised walk needs a continuous run and an outside stair.
