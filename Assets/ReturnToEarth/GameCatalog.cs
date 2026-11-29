using System;

namespace ReturnToEarth
{
    internal readonly struct Cost
    {
        public readonly string Item;
        public readonly int Count;
        public Cost(string item, int count) { Item = item; Count = count; }
    }

    internal sealed class Recipe
    {
        public readonly string Product, Kind, Station;
        public readonly int Tier, Seconds;
        public readonly Cost[] Costs;
        public Recipe(string product, string kind, string station, int tier, int seconds, params Cost[] costs)
        {
            Product = product; Kind = kind; Station = station; Tier = tier; Seconds = seconds; Costs = costs;
        }
        public bool Continuous => Kind == "가공" || Kind == "제작" || Kind == "조립";
    }

    internal readonly struct Scrap
    {
        public readonly string Name, Metal;
        public readonly int Tier, Power, Weight, Yield, Chance, Mesh;
        public Scrap(string name, string metal, int tier, int power, int weight, int yield, int chance, int mesh)
        {
            Name = name; Metal = metal; Tier = tier; Power = power; Weight = weight;
            Yield = yield; Chance = chance; Mesh = mesh;
        }
    }

    internal readonly struct Gear
    {
        public readonly string Name;
        public readonly int Power, Angle, Battery, Capacity;
        public readonly float Speed, Range;
        public Gear(string name, int power, float speed, float range, int angle, int battery, int capacity)
        {
            Name = name; Power = power; Speed = speed; Range = range; Angle = angle;
            Battery = battery; Capacity = capacity;
        }
    }

    internal static class Catalog
    {
        // Balance values follow the Return to Home design tables and are provisional.
        public static readonly string[] Planets = { "암석 행성", "사막 행성", "고중력 행성", "빙하 행성", "자기장 행성", "결정 행성" };
        public static readonly int[] Population = { 800, 1100, 1500, 1900, 2600, 3300 };
        public static readonly int[] Radii = { 12, 14, 16, 18, 21, 24 };
        public static readonly string[] Metals = { "철", "구리", "실리콘", "티타늄", "리튬", "네오디뮴", "공간 결정" };
        public static readonly string[] Upgrades = { "흡입력", "이동 속도", "배터리", "적재량" };
        public static readonly Gear[] Tools = {
            new Gear("휴대용 흡입기", 10, 4, 2.5f, 60, 30, 50),
            new Gear("탑승형 청소기", 18, 5.5f, 4, 100, 40, 120),
            new Gear("산업용 자원 수집 차량", 32, 7, 6, 150, 50, 300),
            new Gear("공중 자원 회수선", 60, 9, 9, 360, 60, 800)
        };
        public static readonly Gear[] Collectors = {
            new Gear("로봇청소기", 12, 3, 2, 360, 0, 0),
            new Gear("중력 흡입 타워", 26, 0, 6, 360, 0, 0),
            new Gear("자원 회수 드론 모함", 38, 6, 8, 360, 0, 0),
            new Gear("행성 자원 채집선", 56, 10, 15, 0, 0, 0)
        };
        public static readonly Scrap[] Scrap = {
            new Scrap("구리 전선", "구리", 1, 8, 1, 1, 25, 1),
            new Scrap("철 나사", "철", 1, 8, 1, 1, 25, 0),
            new Scrap("구리 코일", "구리", 1, 12, 2, 2, 15, 4),
            new Scrap("철광석", "철", 1, 12, 2, 2, 20, 10),
            new Scrap("철제 잔해", "철", 1, 16, 3, 4, 15, 6),
            new Scrap("규사 덩어리", "실리콘", 2, 10, 1, 1, 30, 12),
            new Scrap("석영 결정", "실리콘", 2, 20, 2, 2, 20, 12),
            new Scrap("구리 배관", "구리", 2, 20, 2, 2, 20, 9),
            new Scrap("웨이퍼 잔해", "실리콘", 2, 20, 2, 2, 15, 2),
            new Scrap("대형 석영 암석", "실리콘", 2, 27, 3, 4, 15, 12),
            new Scrap("티타늄 광석", "티타늄", 3, 18, 1, 1, 30, 13),
            new Scrap("티타늄 막대", "티타늄", 3, 30, 2, 2, 25, 5),
            new Scrap("티타늄 장갑판", "티타늄", 3, 40, 3, 4, 15, 6),
            new Scrap("철제 기둥", "철", 3, 40, 3, 4, 20, 7),
            new Scrap("티타늄 구조물", "티타늄", 3, 50, 5, 8, 10, 8),
            new Scrap("리튬 광석", "리튬", 4, 28, 1, 1, 30, 14),
            new Scrap("리튬 결정", "리튬", 4, 40, 2, 2, 25, 14),
            new Scrap("냉각 센서 잔해", "실리콘", 4, 40, 2, 2, 20, 3),
            new Scrap("폐배터리", "리튬", 4, 50, 3, 4, 15, 4),
            new Scrap("거대 리튬 광석", "리튬", 4, 60, 5, 8, 10, 14),
            new Scrap("네오디뮴 광석", "네오디뮴", 5, 32, 1, 1, 30, 15),
            new Scrap("영구자석 잔해", "네오디뮴", 5, 50, 2, 2, 25, 7),
            new Scrap("티타늄 선체 잔해", "티타늄", 5, 65, 3, 4, 20, 8),
            new Scrap("대형 자석 링", "네오디뮴", 5, 65, 3, 4, 15, 9),
            new Scrap("거대 자기장 광물", "네오디뮴", 5, 80, 5, 8, 10, 15),
            new Scrap("공간 결정 파편", "공간 결정", 6, 60, 1, 1, 30, 16),
            new Scrap("공간 결정체", "공간 결정", 6, 70, 2, 2, 25, 16),
            new Scrap("공간 결정 군집", "공간 결정", 6, 85, 3, 4, 15, 16),
            new Scrap("자기장 발생 장치", "네오디뮴", 6, 85, 3, 4, 20, 6),
            new Scrap("거대 공간 결정 기둥", "공간 결정", 6, 100, 5, 8, 10, 16)
        };
        public static readonly Recipe[] Recipes = {
            new Recipe("구리선", "가공", "가공기", 1, 2, new Cost("구리", 2)),
            new Recipe("철판", "가공", "가공기", 1, 2, new Cost("철", 2)),
            new Recipe("조립기", "건설", "공장 부지", 1, 0, new Cost("기계 프레임", 4), new Cost("코일", 2)),
            new Recipe("구리 분해기", "건설", "공장 부지", 1, 0, new Cost("철", 8), new Cost("구리", 6)),
            new Recipe("철 분해기", "건설", "공장 부지", 1, 0, new Cost("철", 10), new Cost("구리", 4)),
            new Recipe("제작기", "건설", "공장 부지", 1, 0, new Cost("철판", 8), new Cost("구리선", 4)),
            new Recipe("가공기", "건설", "공장 부지", 1, 0, new Cost("철", 12), new Cost("구리", 6)),
            new Recipe("기계 프레임", "제작", "제작기", 1, 4, new Cost("철판", 2)),
            new Recipe("코일", "제작", "제작기", 1, 4, new Cost("구리선", 2)),
            new Recipe("모터", "조립", "조립기", 1, 8, new Cost("기계 프레임", 2), new Cost("코일", 1)),
            new Recipe("보조 추진 장치", "항행", "조립기", 1, 20, new Cost("모터", 6)),
            new Recipe("웨이퍼", "가공", "가공기", 2, 2, new Cost("실리콘", 2)),
            new Recipe("탑승형 청소기", "개인 장비", "조립기", 2, 30, new Cost("모터", 4), new Cost("제어 모듈", 6)),
            new Recipe("실리콘 분해기", "건설", "공장 부지", 2, 0, new Cost("철판", 8), new Cost("코일", 2)),
            new Recipe("로봇청소기", "자동화 장비", "조립기", 2, 20, new Cost("제어 모듈", 4), new Cost("모터", 2)),
            new Recipe("제어 칩", "제작", "제작기", 2, 4, new Cost("웨이퍼", 2)),
            new Recipe("제어 모듈", "조립", "조립기", 2, 8, new Cost("제어 칩", 2), new Cost("코일", 1)),
            new Recipe("항법 제어 장치", "항행", "조립기", 2, 30, new Cost("제어 모듈", 8), new Cost("모터", 2)),
            new Recipe("티타늄판", "가공", "가공기", 3, 2, new Cost("티타늄", 2)),
            new Recipe("산업용 자원 수집 차량", "개인 장비", "조립기", 3, 45, new Cost("고강도 차체", 8), new Cost("모터", 4)),
            new Recipe("티타늄 분해기", "건설", "공장 부지", 3, 0, new Cost("기계 프레임", 6), new Cost("제어 칩", 3)),
            new Recipe("중력 흡입 타워", "자동화 장비", "조립기", 3, 30, new Cost("고강도 차체", 6), new Cost("제어 모듈", 3)),
            new Recipe("강화 프레임", "제작", "제작기", 3, 4, new Cost("티타늄판", 2)),
            new Recipe("고강도 차체", "조립", "조립기", 3, 8, new Cost("강화 프레임", 2), new Cost("기계 프레임", 1)),
            new Recipe("선체 보강 시스템", "항행", "조립기", 3, 40, new Cost("고강도 차체", 10), new Cost("제어 모듈", 3)),
            new Recipe("전해질", "가공", "가공기", 4, 2, new Cost("리튬", 2)),
            new Recipe("리튬 분해기", "건설", "공장 부지", 4, 0, new Cost("강화 프레임", 4), new Cost("제어 모듈", 2)),
            new Recipe("자원 회수 드론 모함", "자동화 장비", "조립기", 4, 45, new Cost("고출력 배터리", 8), new Cost("제어 모듈", 4)),
            new Recipe("배터리 셀", "제작", "제작기", 4, 4, new Cost("전해질", 2)),
            new Recipe("고출력 배터리", "조립", "조립기", 4, 8, new Cost("배터리 셀", 2), new Cost("제어 칩", 1)),
            new Recipe("장거리 동력 시스템", "항행", "조립기", 4, 45, new Cost("고출력 배터리", 12), new Cost("고강도 차체", 4)),
            new Recipe("영구자석", "가공", "가공기", 5, 2, new Cost("네오디뮴", 2)),
            new Recipe("공중 자원 회수선", "개인 장비", "조립기", 5, 60, new Cost("중력 발생기", 12), new Cost("고출력 배터리", 6)),
            new Recipe("네오디뮴 분해기", "건설", "공장 부지", 5, 0, new Cost("강화 프레임", 4), new Cost("배터리 셀", 4)),
            new Recipe("행성 자원 채집선", "자동화 장비", "조립기", 5, 60, new Cost("중력 발생기", 16), new Cost("고강도 차체", 8)),
            new Recipe("중력 코일", "제작", "제작기", 5, 4, new Cost("영구자석", 2)),
            new Recipe("중력 발생기", "조립", "조립기", 5, 8, new Cost("중력 코일", 2), new Cost("배터리 셀", 1)),
            new Recipe("중력 제어 항행 장치", "항행", "조립기", 5, 60, new Cost("중력 발생기", 16), new Cost("고출력 배터리", 6)),
            new Recipe("안정화 결정", "가공", "가공기", 6, 2, new Cost("공간 결정", 2)),
            new Recipe("공간 결정 분해기", "건설", "공장 부지", 6, 0, new Cost("중력 발생기", 4), new Cost("배터리 셀", 2)),
            new Recipe("최종 귀환선 완성", "귀환", "조립기", 6, 90, new Cost("초공간 추진기", 30), new Cost("중력 발생기", 10), new Cost("고출력 배터리", 10)),
            new Recipe("공간 코어", "제작", "제작기", 6, 4, new Cost("안정화 결정", 2)),
            new Recipe("초공간 추진기", "조립", "조립기", 6, 8, new Cost("공간 코어", 2), new Cost("중력 코일", 1))
        };

        public static readonly Cost[][] UpgradeCosts = {
            new[] { new Cost("철", 12) },
            new[] { new Cost("철판", 8) },
            new[] { new Cost("기계 프레임", 5) },
            new[] { new Cost("실리콘", 16) },
            new[] { new Cost("웨이퍼", 10) },
            new[] { new Cost("제어 칩", 6), new Cost("코일", 1) },
            new[] { new Cost("티타늄", 20) },
            new[] { new Cost("티타늄판", 12) },
            new[] { new Cost("강화 프레임", 8), new Cost("기계 프레임", 1) },
            new[] { new Cost("리튬", 24) },
            new[] { new Cost("전해질", 14) },
            new[] { new Cost("배터리 셀", 10), new Cost("제어 칩", 1) },
            new[] { new Cost("네오디뮴", 30) },
            new[] { new Cost("영구자석", 18) },
            new[] { new Cost("중력 코일", 12), new Cost("강화 프레임", 2) },
            new[] { new Cost("공간 결정", 36) },
            new[] { new Cost("안정화 결정", 22) },
            new[] { new Cost("공간 코어", 15), new Cost("중력 코일", 2) }
        };
        public static readonly Cost[][] AutomationCosts = {
            new[] { new Cost("실리콘", 20) },
            new[] { new Cost("웨이퍼", 13) },
            new[] { new Cost("제어 칩", 8), new Cost("코일", 1) },
            new[] { new Cost("티타늄", 25) },
            new[] { new Cost("티타늄판", 15) },
            new[] { new Cost("강화 프레임", 10), new Cost("기계 프레임", 1) },
            new[] { new Cost("리튬", 30) },
            new[] { new Cost("전해질", 18) },
            new[] { new Cost("배터리 셀", 13), new Cost("제어 칩", 1) },
            new[] { new Cost("네오디뮴", 38) },
            new[] { new Cost("영구자석", 23) },
            new[] { new Cost("중력 코일", 15), new Cost("강화 프레임", 2) },
            new[] { new Cost("공간 결정", 45) },
            new[] { new Cost("안정화 결정", 28) },
            new[] { new Cost("공간 코어", 19), new Cost("중력 코일", 2) }
        };
        public static Recipe Find(string product) => Array.Find(Recipes, r => r.Product == product);
    }
}
