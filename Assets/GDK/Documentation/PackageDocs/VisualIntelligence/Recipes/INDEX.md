# Recipe index (source-validated, Unity not tested)

## SHADER

- shader.soft_selection — OUTBASE_ON

- shader.bold_selection — OUTBASE_ON

- shader.inner_focus — INNEROUTLINE_ON

- shader.reward_glow — GLOW_ON

- shader.rare_item_glow — GLOW_ON

- shader.hit_flash — HITEFFECT_ON

- shader.gentle_flash — HITEFFECT_ON

- shader.dissolve_exit — FADE_ON

- shader.dissolve_enter — FADE_ON

- shader.locked_item — GREYSCALE_ON

- shader.muted_item — GREYSCALE_ON

- shader.hue_variant — HSV_ON

- shader.cool_variant — HSV_ON

- shader.low_saturation — HSV_ON

- shader.negative_pulse — NEGATIVE_ON

- shader.pixel_transition — PIXELATE_ON

- shader.posterized_icon — POSTERIZE_ON

- shader.soft_blur — BLUR_ON

- shader.motion_accent — MOTIONBLUR_ON

- shader.ghost_sprite — GHOST_ON

- shader.alpha_rim — ALPHAOUTLINE_ON

- shader.hologram — HOLOGRAM_ON

- shader.chromatic_accent — CHROMABERR_ON

- shader.glitch_accent — GLITCH_ON

- shader.drop_shadow — SHADOW_ON

- shader.metal_shine — SHINE_ON

- shader.subtle_shine — SHINE_ON

- shader.contrast_boost — CONTRAST_ON

- shader.cutout — ALPHACUTOFF_ON

- shader.rounded_alpha — ALPHAROUND_ON

- shader.hand_drawn — DOODLE_ON

- shader.gentle_wind — WIND_ON

- shader.ripple — ROUNDWAVEUV_ON

- shader.wave — WAVEUV_ON

- shader.uv_offset — OFFSETUV_ON

- shader.horizontal_reveal — CLIPPING_ON

- shader.radial_reveal — RADIALCLIPPING_ON

- shader.scrolling_surface — TEXTURESCROLL_ON

- shader.zoom_accent — ZOOMUV_ON

- shader.distortion — DISTORT_ON

- shader.warp — WARP_ON

- shader.twist — TWISTUV_ON

- shader.rotate_uv — ROTATEUV_ON

- shader.fisheye — FISHEYE_ON

- shader.pinch — PINCH_ON

## VFX

- vfx.coin_pickup — MoneyCoinBlast + SparkExplosionYellow

- vfx.gem_pickup — StarBurst + SparkExplosionBlue

- vfx.chest_open — MagicSoftExplosionYellow + MoneyCoinBlast

- vfx.rare_reward — StarExplosionPink + MagicBuffBlue

- vfx.level_up — MagicNovaYellow + ConfettiBlastBlue

- vfx.victory — ConfettiBlastBlue + StarExplosionOrange

- vfx.quest_complete — BigStarFilled + SparkExplosionYellow

- vfx.achievement — StarBurst + MagicEnchantYellow

- vfx.heal_small — HealOnce + HeartPoof

- vfx.heal_big — HealBig + HeartExplosion

- vfx.heal_nova — HealNova + MagicBuffGreen

- vfx.shield_blue — ShieldBlue + MagicBuffBlue

- vfx.shield_green — ShieldGreen + MagicBuffGreen

- vfx.shield_break — MagicExplosionBlue + SparkRadialExplosionBlue

- vfx.magic_cast_blue — MagicCircleBlue + MagicEnchantBlue

- vfx.magic_cast_green — MagicCircleGreen + MagicEnchantGreen

- vfx.magic_cast_yellow — MagicCircleYellow + MagicEnchantYellow

- vfx.magic_impact — MagicExplosionPink + MagicSoftExplosionPink

- vfx.frost_impact — FrostExplosionBlue + SparkExplosionBlue

- vfx.electric_impact — LightningExplosionYellow + SparkRadialExplosionYellow

- vfx.fire_impact — SmallExplosionFire + SmokeBurstDark

- vfx.water_impact — LiquidExplosionWater + WaterRipple

- vfx.acid_impact — LiquidExplosionAcid + CloudExplosionGreen

- vfx.rock_impact — DustDirtyPoof + SmallExplosionFire

- vfx.metal_hit — MetalHit2D + SparkExplosion2D

- vfx.stun — StunExplosion + StarBurst2D

- vfx.heavy_hit — SpikyExplosionFire + SmokeBurstDark

- vfx.enemy_disappear — SoulExplosionPurple + SmokeBurstWhite

- vfx.dash_start — DustDirtyPoofSoft + SparkExplosionBlue

- vfx.landing — DustDirtyPoof + SmokeBurstWhite

- vfx.splash_small — WaterSurfaceSplashSmall + WaterRipple

- vfx.splash_large — WaterSurfaceSplash + BubbleBlastUnderwater

- vfx.portal_blue — SimplePortalBlue + MagicNovaBlue

- vfx.portal_gold — SimplePortalGold + MagicNovaYellow

- vfx.portal_purple — SpinPortalPurple + MysticExplosionPurple

- vfx.ambient_fire — CartoonFireTorchRed + SmokeWhiteSoft

- vfx.ambient_magic — FireFliesBlue + MagicAuraBlue

- vfx.ambient_water — WaterFall2D + WaterRipple

- vfx.balloon_pop — BalloonPopExplosion + StarPoof

- vfx.heart_reward — EmojiHeart + HeartPoof

- vfx.bonus_coins — MoneyCoinDirectional + SparkRadialExplosionYellow

- vfx.boss_defeat — ExplosionNovaFire + SmokeExplosionDark

## UI

- ui.main_menu — 5 visual slots

- ui.shop — 22 visual slots

- ui.inventory — 39 visual slots

- ui.stage_select — 12 visual slots

- ui.reward_popup — 5 visual slots

- ui.gameplay_hud — 5 visual slots

- ui.pause_menu — 5 visual slots

- ui.settings — 7 visual slots

- ui.victory — 5 visual slots

- ui.defeat — 5 visual slots

- ui.daily_rewards — 24 visual slots

- ui.quest_list — 7 visual slots

- ui.upgrade — 6 visual slots

- ui.character_select — 8 visual slots

- ui.leaderboard — 8 visual slots

- ui.profile — 7 visual slots

- ui.loading — 4 visual slots

- ui.tutorial — 5 visual slots

- ui.confirm_purchase — 6 visual slots

- ui.insufficient_currency — 5 visual slots

- ui.network_error — 5 visual slots

- ui.mailbox — 7 visual slots

- ui.battle_pass — 12 visual slots

- ui.currency_hud — 6 visual slots

- ui.toast — 1 visual slots

## CROSS

- cross.coin_collected — ui.reward_popup / vfx.coin_pickup / shader.subtle_shine

- cross.gem_collected — ui.reward_popup / vfx.gem_pickup / shader.reward_glow

- cross.chest_opened — ui.reward_popup / vfx.chest_open / shader.metal_shine

- cross.rare_unlocked — ui.inventory / vfx.rare_reward / shader.rare_item_glow

- cross.level_up — ui.upgrade / vfx.level_up / shader.reward_glow

- cross.victory — ui.victory / vfx.victory / shader.metal_shine

- cross.quest_completed — ui.quest_list / vfx.quest_complete / shader.soft_selection

- cross.achievement_unlocked — ui.reward_popup / vfx.achievement / shader.rare_item_glow

- cross.health_restored — ui.gameplay_hud / vfx.heal_small / shader.gentle_flash

- cross.full_heal — ui.gameplay_hud / vfx.heal_big / shader.reward_glow

- cross.heal_area — ui.gameplay_hud / vfx.heal_nova / shader.reward_glow

- cross.shield_activated — ui.gameplay_hud / vfx.shield_blue / shader.alpha_rim

- cross.shield_broken — ui.gameplay_hud / vfx.shield_break / shader.hit_flash

- cross.spell_activated — ui.gameplay_hud / vfx.magic_cast_blue / shader.hologram

- cross.spell_impact — ui.gameplay_hud / vfx.magic_impact / shader.hit_flash

- cross.frost_hit — ui.gameplay_hud / vfx.frost_impact / shader.cool_variant

- cross.electric_hit — ui.gameplay_hud / vfx.electric_impact / shader.chromatic_accent

- cross.enemy_hit — ui.gameplay_hud / vfx.metal_hit / shader.hit_flash

- cross.enemy_defeated — ui.gameplay_hud / vfx.enemy_disappear / shader.dissolve_exit

- cross.dash — ui.gameplay_hud / vfx.dash_start / shader.motion_accent

- cross.landing — ui.gameplay_hud / vfx.landing / shader.gentle_flash

- cross.water_entered — ui.gameplay_hud / vfx.splash_small / shader.ripple

- cross.portal_entered — ui.loading / vfx.portal_blue / shader.dissolve_exit

- cross.portal_exited — ui.gameplay_hud / vfx.portal_gold / shader.dissolve_enter

- cross.fire_environment — ui.gameplay_hud / vfx.ambient_fire / shader.gentle_wind

- cross.magical_zone — ui.gameplay_hud / vfx.ambient_magic / shader.warp

- cross.bonus_collected — ui.currency_hud / vfx.bonus_coins / shader.subtle_shine

- cross.boss_defeated — ui.victory / vfx.boss_defeat / shader.dissolve_exit

- cross.purchase_success — ui.reward_popup / vfx.coin_pickup / shader.reward_glow

- cross.daily_claimed — ui.daily_rewards / vfx.quest_complete / shader.metal_shine
