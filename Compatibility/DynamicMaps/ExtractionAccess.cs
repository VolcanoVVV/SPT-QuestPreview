using System;
using System.Collections.Generic;

namespace ObjectsPreview.Integrations
{
    // Dynamic Maps 1.4 static Extract markers have no role field. Match in map
    // space (world X/Z), independent of translation, order and duplicate labels.
    // SPT 5.0 EFT 48982 locations/*/base.json exits + scene Scav exits.
    internal static class ExtractionAccess
    {
        private enum Side { Disabled, Pmc, Scav, Both }

        private static readonly Dictionary<string, (float X, float Y, Side Access, string PmcId)[]> Maps =
            new(StringComparer.OrdinalIgnoreCase)
        {
            ["bigmap"] = new (float, float, Side, string)[]
            {
                (643.4f, 126.87f, Side.Scav, null), // 军事基地检查站
                (539.39f, 200.34f, Side.Scav, null), // 石间小路
                (489.06f, 221.39f, Side.Both, "ex_customs_pmc_rail_milbase"), // 通往军事基地的铁路
                (181.77f, 214.01f, Side.Scav, null), // 老路大门
                (15.37f, 127.94f, Side.Scav, null), // 狙击手路障
                (-142.55f, 46.91f, Side.Scav, null), // 通往港口的铁路
                (-331.09f, -85.24f, Side.Scav, null), // 十字路口
                (-248.54f, -232.99f, Side.Scav, null), // 拖车停车场工人棚屋
                (-166.02f, -218.38f, Side.Scav, null), // 通往塔科夫的铁路
                (50.74f, -69.82f, Side.Scav, null), // 17号仓库
                (205.59f, 3.31f, Side.Scav, null), // 工厂棚屋
                (341.57f, -25.85f, Side.Scav, null), // 4号仓库
                (301.64f, -197.94f, Side.Scav, null), // 老加油站
                (654.53f, -160.49f, Side.Scav, null), // 工厂远角
                (671.13f, -54.67f, Side.Scav, null), // 行政区大门
                (652.24f, -27.12f, Side.Scav, null), // Scav 检查站
                (200.98f, -153.09f, Side.Pmc, "ex_customs_pmc_zb1013"), // ZB-013
                (181.08f, 213.25f, Side.Pmc, "ex_customs_pmc_auto"), // 宿舍载具撤离点
                (621.44f, -127.7f, Side.Both, "ex_customs_pmc_zb1011"), // ZB-1011
                (-335.12f, -73.98f, Side.Pmc, "ex_customs_pmc_crossroads"), // 十字路口
                (309.5f, -174.32f, Side.Pmc, "ex_customs_pmc_gasstation"), // 老加油站
                (-313.72f, -233.28f, Side.Both, "ex_customs_pmc_trailerpark"), // 拖车停车场
                (-14.5f, -138.45f, Side.Scav, null), // RUAF路障
                (139.59f, -324.71f, Side.Pmc, "ex_customs_pmc_flare"), // 铁路通道（信号棒）
                (100.56f, -44.42f, Side.Both, "ex_customs_coop_boiler"), // 地下室锅炉房（合作撤离）
            },
            ["factory4_day"] = new (float, float, Side, string)[]
            {
                (-15.72f, 40.11f, Side.Scav, null), // 监控地堡大门
                (17.83f, 39.89f, Side.Scav, null), // 办公室窗户
                (73.89f, -29.08f, Side.Pmc, "Cellars"), // 地下室
                (58.43f, 63.3f, Side.Both, "Gate 3"), // 3号门
                (-63.67f, 55.88f, Side.Pmc, "Gate 0"), // 0号门
                (-17.53f, -61.27f, Side.Pmc, "Gate m"), // 医疗帐篷大门
                (23.76f, 68.94f, Side.Pmc, "Gate_o"), // 庭院大门
            },
            ["Sandbox"] = new (float, float, Side, string)[]
            {
                (26.16f, -82.53f, Side.Both, "Scav_coop_exit"), // Scav检查站 (合作撤离点)
                (-19.51f, 114.94f, Side.Pmc, "Sandbox_VExit"), // 警方封锁线 (载具撤离点)
                (151.62f, -97.46f, Side.Both, "Unity_free_exit"), // EMERCOM 检查站
                (-16.12f, 335.06f, Side.Both, "Nakatani_stairs_free_exit"), // Nakatani地下室楼梯
                (218.22f, -38.51f, Side.Pmc, "Sniper_exit"), // Mira大道（信号棒）
            },
            ["Icebreaker"] = new (float, float, Side, string)[]
            {
                (0.28f, -66.03f, Side.Pmc, "Heli"), // 直升机
            },
            ["Interchange"] = new (float, float, Side, string)[]
            {
                (-321.56f, 266.74f, Side.Both, "ex_interchange_pmc_emercom"), // EMERCOM 检查站
                (474.82f, -433.99f, Side.Both, "ex_interchange_pmc_railway"), // 铁路撤离点
                (-302.89f, -367.73f, Side.Pmc, "ex_interchange_pmc_auto"), // 发电站（载具撤离点）
                (-97.48f, -73.09f, Side.Both, "ex_interchange_coop_basement"), // Scav 营地（合作撤离点）
                (613.9f, 71.3f, Side.Pmc, "ex_interchange_pmc_sniper"), // 通往河边的小路（信号弹）
                (-47.73f, 44.05f, Side.Pmc, "ex_interchange_pmc_saferoom"), // 安全屋撤离点
            },
            ["laboratory"] = new (float, float, Side, string)[]
            {
                (-112.15f, -408.64f, Side.Pmc, "lab_Elevator_Cargo"), // 货运电梯
                (-282.3f, -334.9f, Side.Pmc, "lab_Elevator_Main"), // 主电梯
                (-144.87f, -399.38f, Side.Pmc, "lab_Vent"), // 通风管道
                (-112.42f, -343.99f, Side.Pmc, "lab_Elevator_Med"), // 医疗电梯
                (-122.89f, -258.32f, Side.Pmc, "lab_Under_Storage_Collector"), // 污水管道
                (-231.73f, -434.82f, Side.Pmc, "lab_Parking_Gate"), // 停车场大门
                (-170.66f, -240.77f, Side.Pmc, "lab_Hangar_Gate"), // 机库大门
            },
            ["Labyrinth"] = new (float, float, Side, string)[]
            {
                (-7.31f, 40.13f, Side.Pmc, "labir_exit"), // 向上通路
            },
            ["Lighthouse"] = new (float, float, Side, string)[]
            {
                (-68.3f, 318.11f, Side.Both, "tunnel_shared"), // 隧道(合作撤离点)
                (-281.3f, 420.8f, Side.Scav, null), // 南部大陆塌方处
                (133.07f, 286.84f, Side.Scav, null), // 浮动码头下方的藏身处
                (180.66f, -485.94f, Side.Scav, null), // 洞穴Scav藏身处
                (-152.56f, -794.1f, Side.Scav, null), // 厂区大门
                (-328.95f, -784.36f, Side.Pmc, "V-Ex_light"), // 通往军事基地的载具撤离点
                (-172.35f, -6.39f, Side.Pmc, "Alpinist_light"), // 山间小路
                (-364.4f, -121.4f, Side.Both, "Shorl_free"), // 通往海岸线的路
                (111.94f, -991.98f, Side.Pmc, "Nothern_Checkpoint"), // 北部检查站
                (-295.8f, 420.6f, Side.Pmc, "Coastal_South_Road"), // 南部大陆
                (6.27f, -873.78f, Side.Both, "EXFIL_Train"), // 装甲列车
            },
            ["RezervBase"] = new (float, float, Side, string)[]
            {
                (-124.67f, -144.92f, Side.Both, "EXFIL_ScavCooperation"), // Scav之地(合作撤离点)
                (-261.41f, 47.95f, Side.Scav, null), // 山边围墙缺口
                (-37.08f, -184f, Side.Scav, null), // 加热管道
                (120.78f, -120.35f, Side.Scav, null), // 库房密闭门
                (61.97f, 134.31f, Side.Scav, null), // 检查点围墙
                (-121.48f, 172.25f, Side.Pmc, "EXFIL_Bunker_D2"), // D-2
                (61.92f, -190.54f, Side.Pmc, "EXFIL_Bunker"), // 地堡密闭门
                (-12.8f, 206.78f, Side.Pmc, "Alpinist"), // 峭壁斜坡
                (40.18f, 76.45f, Side.Pmc, "EXFIL_vent"), // 下水道检修孔
                (144.99f, -147.35f, Side.Both, "EXFIL_Train"), // 装甲列车
            },
            ["Shoreline"] = new (float, float, Side, string)[]
            {
                (-458.15f, 567.29f, Side.Scav, null), // 灯塔
                (366.62f, 332.51f, Side.Scav, null), // 被毁的道路
                (-296.95f, -100.89f, Side.Scav, null), // 东楼健身房入口
                (-256.87f, -149.78f, Side.Scav, null), // 行政楼地下室
                (-729.4f, -255.1f, Side.Both, "Smugglers_Trail_coop"), // 走私者通道（合作撤离点）
                (-543.26f, -379.65f, Side.Pmc, "Shorl_V-Ex"), // 通往北方的路（载具撤离点）
                (-859.05f, 0.49f, Side.Both, "Road to Customs"), // 通往海关的路
                (-1025.05f, 297.65f, Side.Pmc, "Road_at_railbridge"), // 铁路桥
                (376.36f, 319.25f, Side.Pmc, "Tunnel"), // 隧道
                (448.9f, -254.6f, Side.Pmc, "Lighthouse_pass"), // 通往灯塔的路
                (-332.59f, 561.26f, Side.Pmc, "Pier Boat"), // 码头的船
                (-214.3f, -361.8f, Side.Pmc, "RedRebel_alp"), // 攀岩者之路
            },
            ["TarkovStreets"] = new (float, float, Side, string)[]
            {
                (-249.01f, 243.8f, Side.Scav, null), // 墓穴入口
                (-124.13f, 425.74f, Side.Scav, null), // 通风管道
                (276.11f, 345.39f, Side.Scav, null), // 下水道
                (259.57f, 48.72f, Side.Scav, null), // 大街拱门旁入口
                (97.9f, -160.07f, Side.Scav, null), // Cardinal公寓停车场
                (-162.65f, -7.08f, Side.Scav, null), // Klimov大街交易中心
                (-113.71f, 65.63f, Side.Both, "Exit_E10_coop"), // Pinewood地下室(合作撤离点)
                (-148.95f, 500.15f, Side.Pmc, "E8_yard"), // 院子
                (-2.19f, 461.23f, Side.Pmc, "E7_car"), // Primorsky大道(载具撤离点)
                (-44.74f, -72.65f, Side.Pmc, "E1"), // 升降梯
                (312.74f, 405.96f, Side.Pmc, "E4"), // 坠机现场
                (-267.04f, 219.48f, Side.Pmc, "E2"), // 污水河
                (-248.97f, 344.27f, Side.Pmc, "E3"), // 受损的房屋
                (216.3f, 272.3f, Side.Pmc, "E5"), // 倒塌的吊车
                (211.34f, 82.31f, Side.Disabled, null), // Scav 检查站
                (-263.41f, 43.19f, Side.Pmc, "E9_sniper"), // Klimov大街（信号棒）
                (213.12f, -104.96f, Side.Pmc, "E7"), // 展览馆
            },
            ["Woods"] = new (float, float, Side, string)[]
            {
                (93.17f, -843.98f, Side.Both, "Factory Gate"), // 友谊桥（合作撤离点）
                (195.55f, 259.21f, Side.Scav, null), // 亡者之所
                (176.64f, 215.86f, Side.Scav, null), // 那艘船
                (413.48f, 240.5f, Side.Scav, null), // Scav小屋
                (220.43f, -705.8f, Side.Scav, null), // Scav地堡
                (-206.59f, -215.98f, Side.Scav, null), // 山间仓库
                (-509.36f, -35.33f, Side.Scav, null), // 东部岩石
                (-517.93f, 149.19f, Side.Scav, null), // 老加油站
                (-134.26f, 419.8f, Side.Both, "RUAF Gate"), // RUAF路障
                (-389.16f, 11.04f, Side.Pmc, "ZB-016"), // ZB-016
                (447.66f, 57.46f, Side.Pmc, "ZB-014"), // ZB-014
                (-527.87f, 288.23f, Side.Both, "UN Roadblock"), // UN路障
                (-484.56f, -506.41f, Side.Pmc, "South V-Ex"), // 大桥载具撤离点
                (347.16f, 360.07f, Side.Both, "Outskirts"), // 郊区
                (-557.32f, -67.05f, Side.Pmc, "un-sec"), // 北部UN路障
                (573.99f, -85.26f, Side.Pmc, "wood_sniper_exit"), // 输电通道（信号棒）
            },
        };

        internal static bool Allows(string map, float x, float y, bool scav, string label,
            bool named, out string pmcId)
        {
            pmcId = null;
            if (Maps.TryGetValue(map, out var points))
            {
                foreach (var point in points)
                {
                    float dx = x - point.X, dy = y - point.Y;
                    if (dx * dx + dy * dy > 1f) continue;
                    if (!scav) pmcId = point.PmcId;
                    return point.Access == Side.Both || point.Access == (scav ? Side.Scav : Side.Pmc);
                }
            }
            // A custom named exit still has to pass the objective name matcher.
            // Do not enumerate unidentified pins in a general survival preview.
            return named || label.Contains("合作撤离") || label.Contains("合作撤離") ||
                label.IndexOf("co-op", StringComparison.OrdinalIgnoreCase) >= 0 ||
                label.IndexOf("coop", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
