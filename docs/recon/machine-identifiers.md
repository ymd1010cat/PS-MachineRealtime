# 机器 identifier 清单（静态提取，候选）

> **权威清单在运行时**：Mod M1 载入存档后会写出
> `%LocalLow%\Questing Goose Studio\Probably Stolen\ModData\machine_realtime\machine-dump.txt`，
> 其中 §A 就是游戏里真实存在的机器 identifier 清单。
>
> 本文件是**不进游戏也能看**的静态候选：扫描 `Assembly-CSharp.dll` 里 `Machine*` / `Vending*` /
> `ShipHelper` 类型方法体的 `ldstr` 字面量，再按“类型名 → snake_case”做匹配打分。
> 脚本：`scripts/dump_machine_identifiers.ps1`（提取）+ `scripts/render_machine_identifiers.py`（渲染）。

## A. 高置信度：类名与字面量完全对应（19 条）

| 机器类 | 期望 identifier | 字面量证据 |
|---|---|---|
| `MachineBlender` | `blender` | `blender` |
| `MachineBottlePrinter` | `bottle_printer` | `bottle_printer` |
| `MachineCassettePlayer` | `cassette_player` | `cassette_player` |
| `MachineChemFinisher` | `chem_finisher` | `chem_finisher` |
| `MachineDealMaker` | `deal_maker` | `dealmaker` |
| `MachineDesequencer` | `desequencer` | `desequencer` |
| `MachineDnaManipulator` | `dna_manipulator` | `dna_manipulator` |
| `MachineEvaporator` | `evaporator` | `evaporator` |
| `MachineFridge` | `fridge` | `fridge` |
| `MachineFurnace` | `furnace` | `furnace` |
| `MachineHeatingPlate` | `heating_plate` | `heating_plate` |
| `MachineHydroponic` | `hydroponic` | `hydroponic` |
| `MachineMoistureFarm` | `moisture_farm` | `moisture_farm` |
| `MachineProjector` | `projector` | `projector` |
| `MachinePurifier` | `purifier` | `purifier` |
| `MachineRAS` | `ras` | `ras` |
| `MachineStorageCoordinator` | `storage_coordinator` | `storage_coordinator` |
| `MachineTurboBoosterAdv` | `turbo_booster_adv` | `turbo_booster_adv` |
| `MachineWineRack` | `wine_rack` | `wine_rack` |

### 高置信度去重清单

```
blender  bottle_printer  cassette_player  chem_finisher  dealmaker  desequencer
dna_manipulator  evaporator  fridge  furnace  heating_plate  hydroponic
moisture_farm  projector  purifier  ras  storage_coordinator  turbo_booster_adv
wine_rack
```

## B. 疑似但未证实（5 条，必须靠运行时 dump 确认）

| 机器类 | 期望 identifier | 候选字面量（可能只是贴图/模块 id） |
|---|---|---|
| `MachineAlarm` | `alarm` | `alarm_system` |
| `MachineAutoButcher` | `auto_butcher` | `auto_butcher_count_protected` |
| `MachineMeatCulture` | `meat_culture` | `meat_culture_machine` |
| `MachinePrinter` | `printer` | `printer_module_cnc` |
| `VendingFountainHelper` | `fountain_helper` | `fountain` |

## C. 静态扫描未命中（13 条，必须靠运行时 dump）

- `MachineBoxDispenser`（期望 `box_dispenser`）
- `MachineBrokenHelper`（期望 `broken_helper`）
- `MachineFeedDispenser`（期望 `feed_dispenser`）
- `MachineHelper`（期望 `helper`）
- `MachineProgressHelper`（期望 `progress_helper`）
- `MachineRecharger`（期望 `recharger`）
- `MachineryButton`（期望 `ry_button`）
- `MachineryHelper`（期望 `ry_helper`）
- `MachineryRadioButton`（期望 `ry_radio_button`）
- `MachineryStyle`（期望 `ry_style`）
- `MachineryTabs`（期望 `ry_tabs`）
- `VendingMachineHelper`（期望 `machine_helper`）
- `VendingRecipeManager`（期望 `recipe_manager`）

## D. 原始字面量全集（559 个，含标签 / UI key，仅供检索）

<details><summary>展开</summary>

```
a8aea5  advanced_flux_agent  alarm_module_transmitter  alarm_system  alarm_system_r  alcohol  ammo_box  animal_feeder
apply  armor_conditioner_system  armor_item  armored_hull  auto_butcher_count_protected  autonomous_medical_system  base_water  batteries
battery100  battery_hub  battery_insert  battery_removed  beis_icecream  bevel_frame  blank_card  blank_card_wip
blank_keycard  blender  blender_b  bottle_printer  bottled_water  bottled_water_premium  broken_alarm  broken_furnace
broken_moisture_farm  butcher  button_hover  button_normal  button_pressed  c4c4b0  cassette  cassette_insert
cassette_player  cassette_remove  caviar  cc4849  cell  chem_finisher  chem_finisher_b  chemical_contaminant
chill  chilled  chip  civilian_hull  click_vintage  common_ore  container  control
controls  core  d5d2b8  d9d9d9  dba873  deal_maker  dealmaker  default
desequencer  desequencer_r  dispenser  distillate  dna_disk_black_empty  dna_disk_black_full  dna_disk_blue_full  dna_disk_green_full
dna_disk_purple_full  dna_disk_red_full  dna_manipulator  dna_manipulator_module_negative_filter  dna_manipulator_module_positive_filter  dna_manipulator_module_precision  dna_manipulator_module_stabilizer  dna_manipulator_working
down  eject  energy_credit  evaporator  evaporator_b  evaporator_module_solvent_recovery  exotic_fuel  extract
fff09b  filters  firstaid_box  flat  flux_agent  fountain  fountain0  freeze
fridge  frozen  furnace  furnace_module_blast  furnace_module_junk  gibber  heating_plate  heating_plate_b
heavy_duty_hull  heavy_metal  hemostatic_bandage_item  hq_water  hydroponic  hydroponic_off  hydroponic_system  icon_note
icon_power  input  input_disk  intake  interface_click  inventory  is_machinery_powered  item_3d_printer_desc
item_3d_printer_instruction_flavor  item_3d_printer_instruction_name  item_3d_printer_instruction_short  item_3d_printer_name  item_age_well_desc  item_age_well_instruction_flavor  item_age_well_instruction_name  item_age_well_name
item_alarm_instruction_flavor  item_alarm_instruction_name  item_auto_butcher_desc  item_auto_butcher_flavor  item_auto_butcher_name  item_blender_desc  item_blender_name  item_bottle_printer_flavor
item_bottle_printer_name  item_cassette_player_name  item_chem_finisher_desc  item_chem_finisher_name  item_common_electronic_name  item_desequencer_desc  item_desequencer_flavor  item_desequencer_instruction_flavor
item_desequencer_instruction_name  item_desequencer_name  item_evaporator_desc  item_evaporator_instruction_flavor  item_evaporator_instruction_name  item_evaporator_name  item_feature_chilled  item_feature_frozen
item_feature_ice_cold  item_fridge_desc  item_fridge_name  item_furnace_desc  item_furnace_instruction_flavor  item_furnace_instruction_name  item_furnace_instruction_short  item_furnace_name
item_heating_plate_desc  item_heating_plate_name  item_hydroponic_desc  item_hydroponic_instruction_flavor  item_hydroponic_instruction_name  item_hydroponic_instruction_short  item_hydroponic_name  item_metal_ingot_name
item_mirage_projector_desc  item_mirage_projector_flavor  item_mirage_projector_name  item_modified_access_card_name  item_moisture_farm_desc  item_moisture_farm_desc_shared_air  item_moisture_farm_flavor  item_moisture_farm_instruction_flavor
item_moisture_farm_instruction_name  item_moisture_farm_instruction_short  item_moisture_farm_name  item_projector_instruction_flavor  item_projector_instruction_name  item_ras_desc  item_ras_name  item_ras_water_tank_desc
item_ras_water_tank_name  item_recharger_desc  item_recharger_name  item_scrap_metal_name  item_security_alarm_desc  item_security_alarm_flavor  item_security_alarm_name  item_storage_coordinator_desc
item_storage_coordinator_name  item_vending_fountain_core_name  item_vending_fountain_desc  item_vending_fountain_flavor  item_vending_fountain_name  item_vending_machine_core_name  item_vending_machine_desc  item_vending_machine_flavor
item_vending_machine_name  item_water_purifier_desc  item_water_purifier_flavor  item_water_purifier_instruction_flavor  item_water_purifier_instruction_name  item_water_purifier_instruction_short  item_water_purifier_name  junk
large_bottled_water  large_storage_bay  livestock_feed_dispenser_desc  livestock_feed_dispenser_empty  livestock_feed_dispenser_name  machinery  machinery_drawn_power  machinery_received_power
makeshift_hull  manufacture  meat_culture_machine  mech_alarm_label_module  mech_alarm_theft_prevention_rate  mech_auto_butcher_age_min  mech_auto_butcher_age_range  mech_auto_butcher_btn_butcher_content
mech_auto_butcher_btn_butcher_now  mech_auto_butcher_btn_copy  mech_auto_butcher_btn_paste  mech_auto_butcher_harvest_age  mech_auto_butcher_harvest_carcasses  mech_auto_butcher_harvest_off  mech_auto_butcher_harvest_weight  mech_auto_butcher_info_count_protected
mech_auto_butcher_keep_females  mech_auto_butcher_keep_males  mech_auto_butcher_label_harvest  mech_auto_butcher_label_keep  mech_auto_butcher_label_output  mech_auto_butcher_label_settings  mech_auto_butcher_label_slot  mech_auto_butcher_notify_tray_full
mech_auto_butcher_tab_cage  mech_auto_butcher_tab_tank  mech_auto_butcher_toggle_collect_roe  mech_auto_butcher_toggle_count_protected  mech_auto_butcher_toggle_cull_prion  mech_auto_butcher_toggle_cull_sick  mech_auto_butcher_toggle_drop  mech_auto_butcher_toggle_fillet_carcasses
mech_auto_butcher_toggle_kill_store  mech_auto_butcher_toggle_spare_egg_layers  mech_auto_butcher_toggle_spare_pregnant  mech_auto_butcher_tooltip_last_run  mech_auto_butcher_tooltip_last_run_roe  mech_auto_butcher_weight_min  mech_auto_butcher_weight_range  mech_blender_btn_start
mech_blender_content_lost  mech_blender_label_container  mech_blender_label_control  mech_blender_label_input  mech_blender_label_module  mech_bottle_printer_btn_print_large  mech_bottle_printer_btn_print_normal  mech_bottle_printer_btn_print_small
mech_bottle_printer_label_control  mech_bottle_printer_label_output  mech_bottle_printer_tooltip_print_large  mech_bottle_printer_tooltip_print_normal  mech_bottle_printer_tooltip_print_small  mech_bottle_printer_tooltip_upgrade  mech_cassette_player_label_cassette  mech_cassette_player_label_controls
mech_cassette_player_label_storage  mech_cassette_player_label_volume  mech_cassette_player_vol_default  mech_cassette_player_vol_value  mech_chem_finisher_btn_configure  mech_chem_finisher_btn_output  mech_chem_finisher_contaminant  mech_chem_finisher_label_container
mech_chem_finisher_label_control  mech_chem_finisher_label_module  mech_chem_finisher_label_output  mech_chem_finisher_no_target  mech_chem_finisher_status_no_target  mech_chem_finisher_status_wet_ingredient  mech_condition_basewater  mech_condition_ghostwater
mech_condition_gutterflow  mech_condition_high_quality_water  mech_condition_pure_water  mech_condition_rustwater  mech_desequencer_label_chip  mech_desequencer_label_input  mech_desequencer_label_module  mech_desequencer_label_output
mech_desequencer_progress  mech_desequencer_status_progress  mech_desequencer_status_ready  mech_desequencer_status_working  mech_drag_module_bay_locked  mech_effect_from_module  mech_evaporator_label_container  mech_evaporator_label_distillate
mech_evaporator_label_module  mech_feed_dispenser_auto_blend_off  mech_feed_dispenser_auto_blend_on  mech_feed_dispenser_empty_confirm  mech_feed_dispenser_feed_up_to  mech_feed_dispenser_industrial  mech_feed_dispenser_mystery_meat  mech_feed_dispenser_other_food
mech_feed_dispenser_pellet  mech_feed_dispenser_species_meat  mech_feed_dispenser_stored  mech_fountain_label_basewater  mech_fountain_label_control  mech_fountain_label_core  mech_fountain_label_hq_water  mech_fountain_label_pure_water
mech_fountain_tooltip_upgrade_power  mech_fridge_label_chill  mech_fridge_label_freeze  mech_fridge_tooltip_upgrade_efficiency  mech_fridge_tooltip_upgrade_header  mech_fridge_tooltip_upgrade_storage  mech_furnace_label_input  mech_furnace_label_module
mech_furnace_label_output  mech_heating_plate_btn_minus  mech_heating_plate_btn_plus  mech_heating_plate_label_container  mech_heating_plate_label_control  mech_heating_plate_label_module  mech_heating_plate_label_target_temp  mech_heating_plate_label_temp
mech_heating_plate_max_temp  mech_heating_plate_speed_fast  mech_heating_plate_speed_slow  mech_heating_plate_speed_very_fast  mech_heating_plate_state_high  mech_heating_plate_state_low  mech_heating_plate_state_off  mech_heating_plate_temp_na
mech_heating_plate_temp_none  mech_hydroponic_growing_prefix  mech_hydroponic_label_module  mech_hydroponic_label_output  mech_hydroponic_label_seed  mech_hydroponic_label_water  mech_hydroponic_status_awaiting_seed  mech_hydroponic_status_growing
mech_hydroponic_status_no_power  mech_hydroponic_status_no_water  mech_hydroponic_status_no_water_power  mech_hydroponic_status_starting  mech_hydroponic_tooltip_ready  mech_hydroponic_tooltip_status  mech_machine_required  mech_machine_required_work
mech_machinery_accumulator  mech_machinery_charging  mech_machinery_charging_paused  mech_machinery_insufficient_power  mech_machinery_low_power  mech_machinery_per_day  mech_machinery_per_day_base  mech_machinery_power_insufficient
mech_machinery_progress  mech_machinery_progress_speed  mech_machinery_ready  mech_machinery_required_energy  mech_module_stat_efficiency  mech_module_stat_performance  mech_module_stat_quality  mech_moisture_farm_label_container
mech_moisture_farm_label_module  mech_moisture_farm_tooltip  mech_moisture_farm_tooltip_running  mech_nightlog_request_mislabel  mech_nightlog_vending_mislabel  mech_printer_label_chip  mech_printer_label_input  mech_printer_label_module
mech_printer_label_output  mech_projector_attractiveness_active  mech_projector_attractiveness_inactive  mech_projector_label_module  mech_purifier_label_container  mech_purifier_label_module  mech_purifier_tooltip_max_purity  mech_purifier_tooltip_removed
mech_ras_btn_blend  mech_ras_eel_power  mech_ras_label_dispenser  mech_ras_label_filters  mech_ras_label_tank  mech_ras_no_water_tank  mech_ras_stock  mech_ras_stock_dead
mech_ras_waste  mech_ras_water  mech_ratio  mech_recharger_label_battery  mech_required_items  mech_status_working  mech_storage_coordinator_no_key  mech_storage_coordinator_no_presets
mech_storage_coordinator_preset_line  mech_storage_coordinator_preset_line_one  mech_transmitter_desc_blackmarket  mech_transmitter_desc_revolution  mech_transmitter_desc_security  mech_transmitter_desc_upperlevel  mech_transmitter_postfix  mech_turbo_booster_progress
mech_turbo_booster_status  mech_turbo_booster_status_ready  mech_turbo_booster_status_recharging  mech_turbo_hypertech_charge  mech_turbo_hypertech_speed  mech_turbo_hypertech_stored  mech_turbo_hypertech_upgrade_hint  mech_vending_btn_transfer
mech_vending_cash_label  mech_vending_label_control  mech_vending_label_core  mech_vending_label_inventory  mech_vending_tooltip_attractiveness  mech_vending_tooltip_markup  mech_vending_tooltip_popular  mech_vending_tooltip_upgrade_power
metal_ingot  mineral  mini_bottle  mining_system  mirage_projector  module  module_insert  module_remove
moisture_farm  moisture_farm_w  nav_system  new_preset  next  note  nudka  nutrifruit_seed
nuts_metal  output  output_disk  paper  passenger_cabin  pause  physical_contaminant  plate_notched
play  postit  power  power_source_item  previous  printer_chip_pistol  printer_module_cnc  printer_module_metal
printer_off  printer_on  progress_frame  projector  propulsion_system  pure_water  purifier  purifier_w
radio_off  radio_off_hover  radio_on  radio_on_hover  radio_pressed  ras  ras_empty  ras_full
ras_tank  ras_water_tank  raw_meat  recharger_base  recharger_g  recharger_o  recharger_top  salvage_system
scanner_activate  scrap_metal  sec_keycard  sec_module  secondary_click  security_alarm  seed  settings
slider_thumb_hover  slider_thumb_normal  small_bottled_water  small_raw_meat  status  steel_sheet_rough  storage  storage_bay
storage_coordinator  sturgeon_roe  tab_plate  tank  target  temp  tilapia_skin_graft  trash_pile
turbo_booster  turbo_booster_adv  turbo_booster_adv_charging  turbo_booster_adv_ready  ui_rep_lost  ui_storage_coordinator_add  ui_storage_coordinator_add_tooltip  ui_storage_coordinator_capture_start
ui_storage_coordinator_chip_tooltip  ui_storage_coordinator_default_name  ui_storage_coordinator_delete_tooltip  ui_storage_coordinator_empty  ui_storage_coordinator_hint_already  ui_storage_coordinator_hint_cant_add  ui_storage_coordinator_hint_click_add  ui_storage_coordinator_hint_idle
ui_storage_coordinator_key_refused  ui_storage_coordinator_key_tooltip  ui_storage_coordinator_missing  ui_storage_coordinator_missing_tooltip  ui_storage_coordinator_name_field  ui_storage_coordinator_new_preset  ui_storage_coordinator_new_preset_tooltip  ui_storage_coordinator_pick_start
ui_storage_coordinator_press_key  ui_storage_coordinator_stop  ui_storage_coordinator_title  vending  vending0  vending_fountain  vending_fountain_core  vending_machine
vending_machine_core  vent  volume  water  water_filter  water_jug  water_purifier  water_recycler_system
water_tank  wine  wine_bottle  wine_bottom  wine_rack  wire  yes
```

</details>

## D. 逐方法明细（提取原始数据）

| 类型 | 方法 | 候选字面量 |
|---|---|---|
| `MachineBrokenHelper` | `LoadBrokenMachine` | `security_alarm, broken_alarm, furnace, broken_furnace, moisture_farm, broken_moisture_farm` |
| `MachineBrokenHelper` | `OnScrewdriverUsed` | `nuts_metal` |
| `MachineBrokenHelper` | `OnWireCutterUsed` | `wire` |
| `MachineBrokenHelper` | `OnWelderUsed` | `scrap_metal` |
| `MachineHelper` | `SetupBatterySlot` | `battery100` |
| `MachineHelper` | `PowerPanel` | `power` |
| `MachineHelper` | `NotePanel` | `note` |
| `MachineHelper` | `CreateLockedModuleBayDragTooltip` | `mech_drag_module_bay_locked` |
| `MachineHelper` | `SetupManualSlot` | `postit` |
| `MachineHelper` | `CreateManual` | `postit` |
| `MachineHelper` | `<SetupBatterySlot>b__15_0` | `power_source_item` |
| `MachineHelper` | `<SetupBatterySlot>b__15_1` | `battery_insert` |
| `MachineHelper` | `<SetupBatterySlot>b__15_2` | `battery_removed` |
| `MachineHelper` | `<SetupManualSlot>b__44_0` | `postit` |
| `MachineProgressHelper` | `CreateSourceItemDefaultTooltip` | `mech_machine_required_work, mech_machine_required` |
| `MachineProgressHelper` | `AddAdditionalItemRequirementsTooltip` | `mech_required_items` |
| `MachineProgressHelper` | `CreateMachineTooltip` | `mech_status_working, mech_desequencer_status_ready` |
| `MachineryHelper` | `IsMachineryToggleOn` | `machinery, is_machinery_powered` |
| `MachineryHelper` | `GetAllMachineryInBase` | `machinery` |
| `MachineryHelper` | `GetAllPoweredOnMachinery` | `machinery, is_machinery_powered` |
| `MachineryHelper` | `InitMachinery` | `machinery, machinery_drawn_power, is_machinery_powered, machinery_received_power` |
| `MachineryHelper` | `GetMachinePowerUsage` | `machinery_drawn_power` |
| `MachineryHelper` | `CanMachineOutput` | `machinery, is_machinery_powered, machinery_received_power` |
| `MachineryHelper` | `ConsumePoweredTag` | `machinery_received_power` |
| `MachineryHelper` | `CreatePowerInsufficientTooltip` | `power_source_item, mech_machinery_power_insufficient` |
| `MachineryHelper` | `CreateMachineryTooltip` | `machinery, machinery_drawn_power, mech_machinery_required_energy, mech_machinery_per_day, mech_machinery_per_day_base, mech_machinery_progress_speed, is_machinery_powered, mech_machinery_accumulator, mech_machinery_charging_paused, mech_machinery_ready, mech_machinery_insufficient_power, mech_machinery_charging, mech_machinery_progress, mech_machinery_low_power` |
| `MachineryHelper` | `AddTooltipModuleBonus` | `mech_module_stat_performance, mech_module_stat_efficiency, mech_module_stat_quality, mech_ratio, mech_effect_from_module` |
| `MachineryHelper` | `CheckLowPowerMode` | `machinery_drawn_power` |
| `MachineryHelper` | `CreateTrashPileTooltip` | `trash_pile` |
| `MachineryHelper` | `<InitMachinery>b__23_6` | `is_machinery_powered` |
| `MachineryHelper` | `<InitDrawTypeMachinery>b__3` | `machinery_drawn_power` |
| `ShipHelper` | `CreatePropulsionSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateNavigationSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreatePowerSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateIndustrialSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateServiceSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateUtilitySlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateHullSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateExternalSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateArmamentSlot` | `steel_sheet_rough` |
| `ShipHelper` | `CreateWildcardSlot` | `steel_sheet_rough` |
| `ShipHelper` | `EquipCargoShip` | `large_storage_bay, propulsion_system, exotic_fuel, storage_bay, nav_system, civilian_hull, battery_hub, energy_credit, water_recycler_system, water_tank, hydroponic_system, firstaid_box, hemostatic_bandage_item` |
| `ShipHelper` | `EquipMilitaryTransportShip` | `propulsion_system, exotic_fuel, storage_bay, nav_system, armored_hull, battery_hub, energy_credit, autonomous_medical_system, armor_conditioner_system` |
| `ShipHelper` | `EquipUtilityShip` | `salvage_system, mining_system, propulsion_system, exotic_fuel, storage_bay, nav_system, heavy_duty_hull, battery_hub, energy_credit` |
| `ShipHelper` | `EquipRefugeeShip` | `propulsion_system, exotic_fuel, passenger_cabin, storage_bay, nav_system, makeshift_hull, battery_hub, energy_credit` |
| `ShipHelper` | `<InitArmorConditionerSystem>b__50_6` | `armor_item` |
| `VendingFountainHelper` | `UnlockVendingFountain` | `vending_fountain, vending_fountain_core` |
| `VendingFountainHelper` | `VendingFountainCore` | `core, item_vending_fountain_core_name` |
| `VendingFountainHelper` | `VendingFountain` | `fountain0, item_vending_fountain_name, item_vending_fountain_flavor, item_vending_fountain_desc` |
| `VendingFountainHelper` | `CreateMachineInventoryWindow` | `mech_vending_cash_label, mech_vending_btn_transfer, mech_fountain_label_basewater, base_water, mech_fountain_label_hq_water, hq_water, mech_fountain_label_pure_water, pure_water, mech_fountain_label_control, control, mech_fountain_label_core, core` |
| `VendingFountainHelper` | `IsWaterSourceMachine` | `water_purifier, moisture_farm` |
| `VendingFountainHelper` | `HandleNight` | `bottled_water, small_bottled_water, mini_bottle, large_bottled_water, fountain` |
| `VendingFountainHelper` | `UpdatePowerUsage` | `machinery_drawn_power` |
| `VendingFountainHelper` | `CreateTooltip` | `vending_fountain_core, mech_vending_tooltip_markup, mech_vending_tooltip_attractiveness, mech_fountain_tooltip_upgrade_power, item_common_electronic_name` |
| `VendingFountainHelper` | `<VendingFountain>b__8` | `mech_vending_cash_label, fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__9` | `mech_vending_cash_label` |
| `VendingFountainHelper` | `<VendingFountain>b__10` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__11` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__12` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__13` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__14` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__15` | `fountain` |
| `VendingFountainHelper` | `<VendingFountain>b__16` | `mech_vending_cash_label` |
| `VendingFountainHelper` | `<VendingFountain>b__17` | `fountain` |
| `VendingMachineHelper` | `UnlockVendingMachine` | `vending_machine, vending_machine_core` |
| `VendingMachineHelper` | `VendingMachineCore` | `core, item_vending_machine_core_name` |
| `VendingMachineHelper` | `VendingMachine` | `vending0, item_vending_machine_name, item_vending_machine_flavor, item_vending_machine_desc` |
| `VendingMachineHelper` | `HandleNight` | `vending` |
| `VendingMachineHelper` | `SettleRequestMislabels` | `mech_nightlog_request_mislabel` |
| `VendingMachineHelper` | `SettleVendingMislabels` | `mech_nightlog_vending_mislabel` |
| `VendingMachineHelper` | `SettleMislabelRep` | `ui_rep_lost` |
| `VendingMachineHelper` | `CreateMachineInventoryWindow` | `mech_vending_cash_label, mech_vending_btn_transfer, mech_vending_label_inventory, inventory, mech_vending_label_control, control, mech_vending_label_core, core` |
| `VendingMachineHelper` | `UpgradeCapacity` | `vending_machine, vending` |
| `VendingMachineHelper` | `UpgradeAttractiveness` | `vending_machine_core, vending_fountain_core` |
| `VendingMachineHelper` | `UpdatePowerUsage` | `machinery_drawn_power` |
| `VendingMachineHelper` | `AddUpgradeHeader` | `mech_fridge_tooltip_upgrade_header` |
| `VendingMachineHelper` | `AddAttractivenessUpgradeLine` | `item_common_electronic_name` |
| `VendingMachineHelper` | `CreateTooltip` | `vending_machine_core, mech_vending_tooltip_markup, mech_vending_tooltip_popular, mech_vending_tooltip_attractiveness, item_metal_ingot_name, mech_fridge_tooltip_upgrade_storage, mech_vending_tooltip_upgrade_power` |
| `VendingMachineHelper` | `<VendingMachine>b__7` | `vending` |
| `VendingMachineHelper` | `<VendingMachine>b__8` | `vending` |
| `VendingMachineHelper` | `<VendingMachine>b__9` | `mech_vending_cash_label` |
| `VendingMachineHelper` | `<VendingMachine>b__10` | `mech_vending_cash_label` |
| `VendingMachineHelper` | `<VendingMachine>b__11` | `vending` |
| `VendingMachineHelper` | `<VendingMachine>b__12` | `mech_vending_cash_label` |
| `MachineAlarm` | `Alarme` | `postit, alarm_system, item_security_alarm_name, item_security_alarm_flavor, item_security_alarm_desc, manufacture` |
| `MachineAlarm` | `CreateMachineInventoryWindow` | `mech_alarm_label_module, module` |
| `MachineAlarm` | `FindAlarmeItem` | `security_alarm` |
| `MachineAlarm` | `CreateAlarmTooltip` | `security_alarm, mech_alarm_theft_prevention_rate` |
| `MachineAlarm` | `CreateNote` | `postit, item_alarm_instruction_name, item_alarm_instruction_flavor` |
| `MachineAlarm` | `ToggleTransmitter` | `mech_transmitter_postfix, mech_transmitter_desc_security, mech_transmitter_desc_blackmarket, mech_transmitter_desc_upperlevel, mech_transmitter_desc_revolution` |
| `MachineAlarm` | `Operate` | `alarm_module_transmitter` |
| `MachineAlarm` | `<Alarme>b__3` | `alarm_system_r, alarm_system` |
| `MachineAlarm` | `<Alarme>b__5` | `alarm_system_r, alarm_system` |
| `MachineAlarm` | `<Alarme>b__6` | `alarm_system` |
| `MachineAlarm` | `<Alarme>b__1_0` | `postit` |
| `MachineAutoButcher` | `CreateAutoButcher` | `mech_auto_butcher_btn_butcher_now, mech_auto_butcher_btn_copy, mech_auto_butcher_btn_paste, mech_auto_butcher_btn_butcher_content, mech_auto_butcher_toggle_drop, mech_auto_butcher_toggle_kill_store, mech_auto_butcher_label_settings, settings, mech_auto_butcher_label_output, output, gibber, item_auto_butcher_name, item_auto_butcher_desc, item_auto_butcher_flavor` |
| `MachineAutoButcher` | `IsTrayItem` | `tilapia_skin_graft` |
| `MachineAutoButcher` | `BuildPage` | `mech_auto_butcher_toggle_count_protected, auto_butcher_count_protected, mech_auto_butcher_keep_females, mech_auto_butcher_keep_males, mech_auto_butcher_label_harvest, mech_auto_butcher_label_keep` |
| `MachineAutoButcher` | `WeightCaption` | `mech_auto_butcher_weight_range, mech_auto_butcher_weight_min` |
| `MachineAutoButcher` | `AgeCaption` | `mech_auto_butcher_age_range, mech_auto_butcher_age_min` |
| `MachineAutoButcher` | `SetupHostSlot` | `gibber` |
| `MachineAutoButcher` | `ButcherDropped` | `blender, mech_auto_butcher_notify_tray_full, default` |
| `MachineAutoButcher` | `Run` | `blender` |
| `MachineAutoButcher` | `IsFishMeat` | `caviar, sturgeon_roe` |
| `MachineAutoButcher` | `GetLastRunText` | `mech_auto_butcher_tooltip_last_run, mech_auto_butcher_tooltip_last_run_roe` |
| `MachineAutoButcher` | `.cctor` | `mech_auto_butcher_harvest_off, mech_auto_butcher_harvest_carcasses, mech_auto_butcher_harvest_weight, mech_auto_butcher_harvest_age, mech_auto_butcher_tab_cage, mech_auto_butcher_toggle_spare_pregnant, mech_auto_butcher_toggle_cull_sick, mech_auto_butcher_toggle_cull_prion, mech_auto_butcher_tab_tank, mech_auto_butcher_toggle_spare_egg_layers, mech_auto_butcher_toggle_fillet_carcasses, mech_auto_butcher_toggle_collect_roe` |
| `MachineAutoButcher` | `<CreateAutoButcher>b__13` | `blender` |
| `MachineAutoButcher` | `<CreateAutoButcher>b__14` | `click_vintage` |
| `MachineAutoButcher` | `<CreateAutoButcher>b__15` | `click_vintage` |
| `MachineAutoButcher` | `<BuildPage>b__59_2` | `mech_auto_butcher_info_count_protected` |
| `MachineBlender` | `Blender` | `blender, item_blender_name, item_blender_desc` |
| `MachineBlender` | `CreateMachineInventoryWindow` | `mech_blender_btn_start, mech_blender_label_module, module, mech_blender_label_input, input, mech_blender_label_container, container, mech_blender_label_control, control` |
| `MachineBlender` | `CreateTooltip` | `blender, mech_blender_content_lost` |
| `MachineBlender` | `<Blender>b__0` | `blender_b` |
| `MachineBlender` | `<Blender>b__1` | `blender` |
| `MachineBlender` | `<Blender>b__2` | `blender` |
| `MachineBottlePrinter` | `BottlePrinter` | `bottle_printer, item_bottle_printer_name, item_bottle_printer_flavor` |
| `MachineBottlePrinter` | `CanUpgradePrinter` | `bottle_printer` |
| `MachineBottlePrinter` | `CreateTooltip` | `bottle_printer, mech_bottle_printer_tooltip_print_small, mech_bottle_printer_tooltip_print_normal, mech_bottle_printer_tooltip_upgrade, mech_bottle_printer_tooltip_print_large` |
| `MachineBottlePrinter` | `CreateMachineInventoryWindow` | `mech_bottle_printer_btn_print_small, mech_bottle_printer_btn_print_normal, mech_bottle_printer_btn_print_large, mech_bottle_printer_label_output, output, mech_bottle_printer_label_control, control` |
| `MachineBottlePrinter` | `<BottlePrinter>b__3` | `small_bottled_water` |
| `MachineBottlePrinter` | `<BottlePrinter>b__4` | `bottled_water` |
| `MachineBottlePrinter` | `<BottlePrinter>b__5` | `large_bottled_water` |
| `MachineBoxDispenser` | `BoxDispenser` | `bottle_printer` |
| `MachineBoxDispenser` | `CreateMachineInventoryWindow` | `output, control` |
| `MachineBoxDispenser` | `<BoxDispenser>b__1` | `ammo_box` |
| `MachineCassettePlayer` | `CassettePlayer` | `cassette_player, item_cassette_player_name` |
| `MachineCassettePlayer` | `ChangeVolumeClick` | `mech_cassette_player_vol_value` |
| `MachineCassettePlayer` | `CreateMachineInventoryWindow` | `previous, play, pause, next, down, mech_cassette_player_vol_default, mech_cassette_player_label_storage, storage, mech_cassette_player_label_cassette, cassette, mech_cassette_player_label_controls, controls, mech_cassette_player_label_volume, volume` |
| `MachineCassettePlayer` | `<CassettePlayer>b__12` | `cassette_insert` |
| `MachineCassettePlayer` | `<CassettePlayer>b__13` | `cassette_remove` |
| `MachineCassettePlayer` | `<CassettePlayer>b__10` | `mech_cassette_player_vol_value` |
| `MachineCassettePlayer` | `<CassettePlayer>b__5_14` | `cassette_insert` |
| `MachineCassettePlayer` | `<CassettePlayer>b__5_15` | `cassette_remove` |
| `MachineChemFinisher` | `ChemFinisher` | `chem_finisher, item_chem_finisher_name, item_chem_finisher_desc` |
| `MachineChemFinisher` | `IntroduceImpurity` | `physical_contaminant` |
| `MachineChemFinisher` | `CreateTooltip` | `chem_finisher, mech_chem_finisher_contaminant` |
| `MachineChemFinisher` | `CreateMachineInventoryWindow` | `mech_chem_finisher_btn_configure, mech_chem_finisher_no_target, mech_chem_finisher_btn_output, mech_chem_finisher_label_module, module, mech_chem_finisher_label_container, container, mech_chem_finisher_label_output, output, mech_chem_finisher_label_control, control` |
| `MachineChemFinisher` | `<ChemFinisher>b__0` | `chem_finisher_b` |
| `MachineChemFinisher` | `<ChemFinisher>b__1` | `chem_finisher` |
| `MachineChemFinisher` | `<ChemFinisher>b__3` | `mech_chem_finisher_no_target, mech_turbo_booster_status, mech_chem_finisher_status_no_target, mech_turbo_booster_status_ready, mech_chem_finisher_status_wet_ingredient` |
| `MachineDealMaker` | `DealMaker` | `postit, dealmaker` |
| `MachineDealMaker` | `TryActivate` | `module_insert` |
| `MachineDealMaker` | `UpdatePowerUse` | `machinery_drawn_power` |
| `MachineDealMaker` | `CreateMachineInventoryWindow` | `module, control` |
| `MachineDealMaker` | `CreateTooltip` | `deal_maker` |
| `MachineDealMaker` | `CreateNote` | `postit` |
| `MachineDealMaker` | `<DealMaker>b__2_0` | `postit` |
| `MachineDesequencer` | `Desequencer` | `sec_module, blank_card, sec_keycard, desequencer, item_desequencer_name, item_desequencer_flavor, item_desequencer_desc, manufacture` |
| `MachineDesequencer` | `CreateMachineDesequencerTooltip` | `mech_desequencer_status_working, mech_desequencer_status_progress, mech_desequencer_status_ready` |
| `MachineDesequencer` | `CreateMachineInventoryWindow` | `mech_desequencer_label_module, module, mech_desequencer_label_chip, chip, mech_desequencer_label_input, input, mech_desequencer_label_output, output` |
| `MachineDesequencer` | `CreateNote` | `postit, item_desequencer_instruction_name, item_desequencer_instruction_flavor` |
| `MachineDesequencer` | `<Desequencer>b__5` | `mech_desequencer_progress, blank_card_wip, item_modified_access_card_name` |
| `MachineDesequencer` | `<Desequencer>b__8` | `desequencer_r, desequencer` |
| `MachineDesequencer` | `<Desequencer>b__9` | `desequencer` |
| `MachineDesequencer` | `<Desequencer>b__5_2` | `blank_keycard` |
| `MachineDesequencer` | `<Desequencer>b__5_10` | `module_insert` |
| `MachineDesequencer` | `<Desequencer>b__5_11` | `module_remove` |
| `MachineDnaManipulator` | `DiskSpriteFor` | `dna_disk_black_empty, dna_disk_purple_full, dna_disk_blue_full, dna_disk_green_full, dna_disk_red_full` |
| `MachineDnaManipulator` | `DnaManipulator` | `dna_manipulator, manufacture` |
| `MachineDnaManipulator` | `UpdateSprite` | `dna_manipulator, dna_manipulator_working` |
| `MachineDnaManipulator` | `PlanOperation` | `apply, extract, dna_manipulator_module_positive_filter, dna_manipulator_module_negative_filter` |
| `MachineDnaManipulator` | `StartOperation` | `module_insert` |
| `MachineDnaManipulator` | `FinishOperation` | `apply, extract, module_remove, scanner_activate` |
| `MachineDnaManipulator` | `HasStabilizer` | `dna_manipulator_module_stabilizer` |
| `MachineDnaManipulator` | `GetPrecisionTrait` | `dna_manipulator_module_precision` |
| `MachineDnaManipulator` | `GetExtractionFilter` | `dna_manipulator_module_positive_filter, dna_manipulator_module_negative_filter` |
| `MachineDnaManipulator` | `SetupInputDiskSlot` | `dna_disk_black_full` |
| `MachineDnaManipulator` | `SetupSeedSlot` | `nutrifruit_seed` |
| `MachineDnaManipulator` | `SetupOutputDiskSlot` | `dna_disk_black_empty` |
| `MachineDnaManipulator` | `CreateMachineInventoryWindow` | `module, input_disk, seed, output_disk, eject` |
| `MachineDnaManipulator` | `CreateNote` | `postit` |
| `MachineDnaManipulator` | `CreateMachineTooltip` | `apply, mech_machine_required_work` |
| `MachineDnaManipulator` | `<DnaManipulator>b__34_3` | `click_vintage` |
| `MachineDnaManipulator` | `<SetupPrecisionModule>b__44_3` | `scanner_activate` |
| `MachineEvaporator` | `Evaporator` | `evaporator, item_evaporator_name, item_evaporator_desc, postit` |
| `MachineEvaporator` | `CreateNote` | `postit, item_evaporator_instruction_name, item_evaporator_instruction_flavor` |
| `MachineEvaporator` | `CreateMachineInventoryWindow` | `mech_evaporator_label_module, module, mech_evaporator_label_container, container, mech_evaporator_label_distillate, distillate` |
| `MachineEvaporator` | `<Evaporator>b__2` | `evaporator_b` |
| `MachineEvaporator` | `<Evaporator>b__3` | `evaporator` |
| `MachineEvaporator` | `<Evaporator>b__7` | `evaporator_module_solvent_recovery, alcohol` |
| `MachineEvaporator` | `<Evaporator>b__0_6` | `postit` |
| `MachineFeedDispenser` | `CreateFeedDispenser` | `mech_blender_btn_start, livestock_feed_dispenser_empty, mech_blender_label_container, storage, mech_blender_label_control, control, animal_feeder, livestock_feed_dispenser_name, livestock_feed_dispenser_desc` |
| `MachineFeedDispenser` | `TargetCaption` | `mech_feed_dispenser_feed_up_to` |
| `MachineFeedDispenser` | `Blend` | `blender` |
| `MachineFeedDispenser` | `CreateSlottedTooltip` | `mech_feed_dispenser_stored` |
| `MachineFeedDispenser` | `CreateTooltip` | `mech_feed_dispenser_stored, mech_feed_dispenser_species_meat, mech_feed_dispenser_mystery_meat, mech_feed_dispenser_other_food, mech_feed_dispenser_pellet, mech_feed_dispenser_industrial, mech_feed_dispenser_auto_blend_off, mech_feed_dispenser_auto_blend_on` |
| `MachineFeedDispenser` | `<CreateFeedDispenser>b__9` | `click_vintage` |
| `MachineFeedDispenser` | `<CreateFeedDispenser>b__10` | `mech_feed_dispenser_empty_confirm, yes` |
| `MachineFeedDispenser` | `MoveNext` | `blender` |
| `MachineFridge` | `Fridge` | `fridge, item_fridge_name, item_fridge_desc` |
| `MachineFridge` | `UpdateFridgePowerUsage` | `machinery_drawn_power` |
| `MachineFridge` | `CreateTooltip` | `mech_fridge_tooltip_upgrade_header, mech_fridge_tooltip_upgrade_storage, item_scrap_metal_name, mech_fridge_tooltip_upgrade_efficiency, item_common_electronic_name` |
| `MachineFridge` | `MayZoneAcceptItem` | `wine_bottle` |
| `MachineFridge` | `IsChillable` | `bottled_water_premium` |
| `MachineFridge` | `IsSpirit` | `nudka` |
| `MachineFridge` | `CreateChilledFeature` | `chilled, item_feature_chilled` |
| `MachineFridge` | `IsFreezable` | `beis_icecream` |
| `MachineFridge` | `CreateFrozenFeature` | `frozen, item_feature_frozen` |
| `MachineFridge` | `IceColdItem` | `chilled` |
| `MachineFridge` | `CreateIceColdFeature` | `item_feature_ice_cold` |
| `MachineFridge` | `HandleColdFeatureExpiry` | `chilled, frozen` |
| `MachineFridge` | `CreateFridgeWindow` | `mech_fridge_label_chill, chill, mech_fridge_label_freeze, freeze` |
| `MachineFurnace` | `Furnace` | `postit, furnace, item_furnace_name, item_furnace_desc, manufacture` |
| `MachineFurnace` | `CreateMachineInventoryWindow` | `mech_furnace_label_module, module, mech_furnace_label_input, input, mech_furnace_label_output, output` |
| `MachineFurnace` | `CreateNote` | `postit, item_furnace_instruction_name, item_furnace_instruction_flavor, item_furnace_instruction_short` |
| `MachineFurnace` | `<Furnace>b__1` | `junk, scrap_metal, common_ore, flux_agent, advanced_flux_agent` |
| `MachineFurnace` | `<Furnace>b__5` | `metal_ingot, scrap_metal` |
| `MachineFurnace` | `<Furnace>b__0_0` | `postit` |
| `MachineFurnace` | `<Furnace>b__0_7` | `scrap_metal` |
| `MachineFurnace` | `<Furnace>b__0_8` | `common_ore` |
| `MachineFurnace` | `<Furnace>b__0_9` | `flux_agent` |
| `MachineFurnace` | `<Furnace>b__0_10` | `advanced_flux_agent` |
| `MachineFurnace` | `<Furnace>b__0_11` | `furnace_module_blast` |
| `MachineFurnace` | `<Furnace>b__0_12` | `furnace_module_junk` |
| `MachineFurnace` | `<Furnace>b__0_14` | `junk` |
| `MachineFurnace` | `<HaveJunkModule>b__4_0` | `furnace_module_junk` |
| `MachineHeatingPlate` | `HeatingPlate` | `mech_heating_plate_btn_minus, mech_heating_plate_btn_plus, mech_heating_plate_label_target_temp, target, heating_plate, item_heating_plate_name, item_heating_plate_desc` |
| `MachineHeatingPlate` | `CreateTooltip` | `heating_plate, mech_heating_plate_max_temp, mech_heating_plate_speed_slow, mech_heating_plate_speed_fast, mech_heating_plate_speed_very_fast` |
| `MachineHeatingPlate` | `CreateMachineInventoryWindow` | `mech_heating_plate_temp_none, mech_heating_plate_state_off, mech_heating_plate_state_low, mech_heating_plate_state_high, mech_heating_plate_label_module, module, mech_heating_plate_label_container, container, mech_heating_plate_label_temp, temp, mech_heating_plate_label_control, control` |
| `MachineHeatingPlate` | `<HeatingPlate>b__0` | `heating_plate_b` |
| `MachineHeatingPlate` | `<HeatingPlate>b__1` | `heating_plate` |
| `MachineHeatingPlate` | `<HeatingPlate>b__4` | `mech_heating_plate_temp_na` |
| `MachineHydroponic` | `Hydroponic` | `hydroponic, item_hydroponic_name, item_hydroponic_desc, manufacture` |
| `MachineHydroponic` | `UpdateSprite` | `hydroponic_off, hydroponic` |
| `MachineHydroponic` | `GetGrowStatus` | `mech_hydroponic_status_no_water_power, mech_hydroponic_status_no_power, mech_hydroponic_status_no_water, mech_hydroponic_status_awaiting_seed, mech_hydroponic_status_starting, mech_hydroponic_status_growing` |
| `MachineHydroponic` | `SetupInputSlot` | `nutrifruit_seed` |
| `MachineHydroponic` | `CreateMachineInventoryWindow` | `mech_hydroponic_label_module, module, mech_hydroponic_label_water, water, mech_hydroponic_label_seed, seed, mech_hydroponic_label_output, output` |
| `MachineHydroponic` | `CreateNote` | `item_hydroponic_instruction_name, item_hydroponic_instruction_flavor, item_hydroponic_instruction_short` |
| `MachineHydroponic` | `CreateMachineTooltip` | `mech_hydroponic_tooltip_status, mech_hydroponic_tooltip_ready` |
| `MachineHydroponic` | `<Hydroponic>b__2` | `mech_hydroponic_growing_prefix` |
| `MachineMeatCulture` | `AutomaticMeatCultureLab` | `raw_meat, meat_culture_machine, manufacture` |
| `MachineMeatCulture` | `CreateDoubleInventoryWindowSlotInput` | `input, storage` |
| `MachineMeatCulture` | `<AutomaticMeatCultureLab>b__2` | `small_raw_meat, raw_meat` |
| `MachineMeatCulture` | `<AutomaticMeatCultureLab>b__0_0` | `small_raw_meat, raw_meat` |
| `MachineMeatCulture` | `<AutomaticMeatCultureLab>b__0_4` | `small_raw_meat` |
| `MachineMeatCulture` | `<AutomaticMeatCultureLab>b__0_5` | `raw_meat` |
| `MachineMoistureFarm` | `MoistureFarm` | `postit, moisture_farm, item_moisture_farm_name, item_moisture_farm_flavor, item_moisture_farm_desc, item_moisture_farm_desc_shared_air, manufacture` |
| `MachineMoistureFarm` | `CanRunTonight` | `moisture_farm` |
| `MachineMoistureFarm` | `GetOutputQualityDisplay` | `mech_condition_gutterflow, mech_condition_rustwater, mech_condition_ghostwater, mech_condition_basewater, mech_condition_high_quality_water, mech_condition_pure_water` |
| `MachineMoistureFarm` | `Fill` | `water_jug` |
| `MachineMoistureFarm` | `CreateTooltip` | `moisture_farm, mech_moisture_farm_tooltip, mech_moisture_farm_tooltip_running` |
| `MachineMoistureFarm` | `CreateMachineInventoryWindow` | `mech_moisture_farm_label_module, module, mech_moisture_farm_label_container, container` |
| `MachineMoistureFarm` | `CreateNote` | `postit, item_moisture_farm_instruction_name, item_moisture_farm_instruction_short, item_moisture_farm_instruction_flavor` |
| `MachineMoistureFarm` | `<MoistureFarm>b__5` | `moisture_farm` |
| `MachineMoistureFarm` | `<MoistureFarm>b__6` | `moisture_farm` |
| `MachineMoistureFarm` | `<MoistureFarm>b__7` | `moisture_farm_w, moisture_farm` |
| `MachineMoistureFarm` | `<MoistureFarm>b__8` | `moisture_farm_w, moisture_farm` |
| `MachineMoistureFarm` | `<MoistureFarm>b__6_1` | `postit` |
| `MachinePrinter` | `Printer` | `postit, printer_chip_pistol, printer_off, item_3d_printer_name, item_3d_printer_desc, manufacture` |
| `MachinePrinter` | `SyncModuleTags` | `printer_module_metal, printer_module_cnc` |
| `MachinePrinter` | `FinishPrinting` | `printer_off` |
| `MachinePrinter` | `CreateMachineInventoryWindow` | `mech_printer_label_module, module, mech_printer_label_input, input, mech_printer_label_chip, chip, mech_printer_label_output, output` |
| `MachinePrinter` | `CreateNote` | `postit, item_3d_printer_instruction_name, item_3d_printer_instruction_flavor, item_3d_printer_instruction_short` |
| `MachinePrinter` | `<Printer>b__4` | `printer_on` |
| `MachinePrinter` | `<Printer>b__23_0` | `postit` |
| `MachinePrinter` | `<Printer>b__23_5` | `module_insert` |
| `MachinePrinter` | `<Printer>b__23_6` | `module_remove` |
| `MachineProjector` | `Projector` | `postit, projector, item_mirage_projector_name, item_mirage_projector_flavor, item_mirage_projector_desc` |
| `MachineProjector` | `CreateMachineInventoryWindow` | `mech_projector_label_module, module` |
| `MachineProjector` | `CreateNote` | `postit, item_projector_instruction_name, item_projector_instruction_flavor` |
| `MachineProjector` | `CreateProjectorTooltip` | `mirage_projector, mech_projector_attractiveness_active, mech_projector_attractiveness_inactive` |
| `MachineProjector` | `<Projector>b__1_0` | `postit` |
| `MachinePurifier` | `WaterPurifier` | `postit, purifier, item_water_purifier_name, item_water_purifier_flavor, item_water_purifier_desc, manufacture` |
| `MachinePurifier` | `CreateMachineInventoryWindow` | `mech_purifier_label_module, module, mech_purifier_label_container, container` |
| `MachinePurifier` | `CreateNote` | `postit, item_water_purifier_instruction_name, item_water_purifier_instruction_flavor, item_water_purifier_instruction_short` |
| `MachinePurifier` | `RemoveLargestFirst` | `water` |
| `MachinePurifier` | `CreateTooltip` | `water_purifier, mech_purifier_tooltip_removed, mech_purifier_tooltip_max_purity` |
| `MachinePurifier` | `.cctor` | `mineral, chemical_contaminant, heavy_metal` |
| `MachinePurifier` | `<WaterPurifier>b__6` | `purifier_w` |
| `MachinePurifier` | `<WaterPurifier>b__7` | `purifier` |
| `MachinePurifier` | `<WaterPurifier>b__8_0` | `postit` |
| `MachineRAS` | `CreateRAS` | `mech_ras_btn_blend, mech_auto_butcher_btn_butcher_now, mech_hydroponic_label_water, water, mech_ras_label_filters, filters, mech_ras_label_dispenser, dispenser, mech_ras_label_tank, tank, mech_auto_butcher_label_slot, butcher, ras_empty, item_ras_name, item_ras_desc, ras_tank, water_filter, animal_feeder` |
| `MachineRAS` | `SpawnRASWithEmptyTank` | `ras, ras_water_tank` |
| `MachineRAS` | `CreateWaterTank` | `item_ras_water_tank_name, ras_tank, ras_water_tank, item_ras_water_tank_desc` |
| `MachineRAS` | `UpdatePowerUsage` | `machinery_drawn_power` |
| `MachineRAS` | `UpdateSprite` | `ras, ras_full, ras_empty` |
| `MachineRAS` | `CreateTooltip` | `mech_ras_no_water_tank, mech_ras_water, mech_ras_waste, mech_ras_stock, mech_ras_stock_dead, mech_ras_eel_power, mech_fridge_tooltip_upgrade_header, mech_fridge_tooltip_upgrade_storage, item_scrap_metal_name, item_metal_ingot_name, mech_fridge_tooltip_upgrade_efficiency, item_common_electronic_name` |
| `MachineRecharger` | `Recharger` | `recharger_base, item_recharger_name, item_recharger_desc, manufacture` |
| `MachineRecharger` | `CreateMachineInventoryWindow` | `mech_recharger_label_battery, batteries` |
| `MachineRecharger` | `<Recharger>b__1` | `power_source_item` |
| `MachineRecharger` | `<Recharger>b__4` | `recharger_top, recharger_g, recharger_o` |
| `MachineRecharger` | `<Recharger>b__1_0` | `power_source_item` |
| `MachineRecharger` | `<Recharger>b__1_5` | `battery_insert` |
| `MachineRecharger` | `<Recharger>b__1_6` | `battery_removed` |
| `MachineStorageCoordinator` | `StorageCoordinator` | `storage_coordinator, item_storage_coordinator_name, item_storage_coordinator_desc` |
| `MachineStorageCoordinator` | `CreateTooltip` | `mech_storage_coordinator_no_presets, mech_storage_coordinator_preset_line, mech_storage_coordinator_preset_line_one` |
| `MachineStorageCoordinator` | `KeyName` | `mech_storage_coordinator_no_key` |
| `MachineStorageCoordinator` | `HandlePick` | `secondary_click, ui_storage_coordinator_pick_start` |
| `MachineStorageCoordinator` | `PickVerdict` | `ui_storage_coordinator_hint_idle, ui_storage_coordinator_hint_cant_add, ui_storage_coordinator_hint_already, ui_storage_coordinator_hint_click_add` |
| `MachineStorageCoordinator` | `HandleKeyCapture` | `secondary_click, ui_storage_coordinator_key_refused` |
| `MachineStorageCoordinator` | `StartPick` | `ui_storage_coordinator_pick_start` |
| `MachineStorageCoordinator` | `StartCapture` | `ui_storage_coordinator_capture_start` |
| `MachineStorageCoordinator` | `GuardEscape` | `storage_coordinator` |
| `MachineStorageCoordinator` | `RestoreCloseOnEscapeIfDue` | `storage_coordinator` |
| `MachineStorageCoordinator` | `OpenWindow` | `storage_coordinator, ui_storage_coordinator_title, paper, item_storage_coordinator_desc, ui_storage_coordinator_new_preset, new_preset, ui_storage_coordinator_new_preset_tooltip, status` |
| `MachineStorageCoordinator` | `SetStatus` | `storage_coordinator, status` |
| `MachineStorageCoordinator` | `AddPreset` | `ui_storage_coordinator_default_name` |
| `MachineStorageCoordinator` | `RebuildList` | `storage_coordinator` |
| `MachineStorageCoordinator` | `FillList` | `ui_storage_coordinator_empty, ui_storage_coordinator_name_field, new_preset, ui_storage_coordinator_add, ui_storage_coordinator_stop, ui_storage_coordinator_add_tooltip, ui_storage_coordinator_press_key, ui_storage_coordinator_key_tooltip, ui_storage_coordinator_delete_tooltip, ui_storage_coordinator_chip_tooltip, ui_storage_coordinator_missing, ui_storage_coordinator_missing_tooltip` |
| `MachineTurboBoosterAdv` | `IsTurboBooster` | `turbo_booster` |
| `MachineTurboBoosterAdv` | `CreateMachineTooltip` | `mech_turbo_booster_status, mech_turbo_booster_progress, mech_turbo_hypertech_charge, mech_turbo_hypertech_stored, mech_turbo_hypertech_speed, mech_turbo_hypertech_upgrade_hint` |
| `MachineTurboBoosterAdv` | `SetHypertechPowerTags` | `machinery_drawn_power` |
| `MachineTurboBoosterAdv` | `GetStatus` | `mech_turbo_booster_status_ready, mech_turbo_booster_status_recharging` |
| `MachineTurboBoosterAdv` | `UpdateSprite` | `turbo_booster_adv_ready, turbo_booster_adv_charging, turbo_booster_adv` |
| `MachineTurboBoosterAdv` | `.cctor` | `fridge, evaporator` |
| `MachineWineRack` | `AgeWell` | `wine_rack, item_age_well_name, item_age_well_desc` |
| `MachineWineRack` | `CreateMachineInventoryWindow` | `mech_purifier_label_module, module, mech_evaporator_label_container, wine` |
| `MachineWineRack` | `CreateNote` | `item_age_well_instruction_name, item_age_well_instruction_flavor` |
| `MachineWineRack` | `<AgeWell>b__6` | `wine_bottom` |
| `VendingRecipeManager` | `AddVendingAnyEnergy` | `power_source_item` |
| `MachineryButton` | `.ctor` | `interface_click` |
| `MachineryRadioButton` | `.ctor` | `interface_click` |
| `MachineryStyle` | `get_BevelFrame` | `bevel_frame` |
| `MachineryStyle` | `get_Intake` | `intake` |
| `MachineryStyle` | `get_PlateNotched` | `plate_notched` |
| `MachineryStyle` | `get_TabPlate` | `tab_plate` |
| `MachineryStyle` | `get_ButtonNormal` | `button_normal` |
| `MachineryStyle` | `get_ButtonHover` | `button_hover` |
| `MachineryStyle` | `get_ButtonPressed` | `button_pressed` |
| `MachineryStyle` | `get_RadioOn` | `radio_on` |
| `MachineryStyle` | `get_RadioOnHover` | `radio_on_hover` |
| `MachineryStyle` | `get_RadioOff` | `radio_off` |
| `MachineryStyle` | `get_RadioOffHover` | `radio_off_hover` |
| `MachineryStyle` | `get_RadioPressed` | `radio_pressed` |
| `MachineryStyle` | `get_ProgressFrame` | `progress_frame` |
| `MachineryStyle` | `get_SliderThumbNormal` | `slider_thumb_normal` |
| `MachineryStyle` | `get_SliderThumbHover` | `slider_thumb_hover` |
| `MachineryStyle` | `get_Cell` | `cell` |
| `MachineryStyle` | `get_Vent` | `vent` |
| `MachineryStyle` | `get_IconPower` | `icon_power` |
| `MachineryStyle` | `get_IconNote` | `icon_note` |
| `MachineryStyle` | `get_White` | `flat` |
| `MachineryStyle` | `.cctor` | `c4c4b0, a8aea5, d9d9d9, dba873, cc4849, d5d2b8, fff09b` |
| `MachineryTabs` | `Select` | `interface_click` |

