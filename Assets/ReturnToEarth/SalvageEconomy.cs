using System;
using System.Collections.Generic;

namespace ReturnToEarth
{
    internal sealed class SurveyLoad
    {
        public readonly int[] Counts = new int[Catalog.Scrap.Length];
        public readonly int Capacity;
        public int Load { get; private set; }
        public int Count { get; private set; }
        public bool Full => Load >= Capacity;
        public SurveyLoad(int capacity) { Capacity = capacity; }
        public bool TryCollect(int id)
        {
            int weight = Catalog.Scrap[id].Weight;
            if (Load + weight > Capacity) return false;
            Counts[id]++;
            Count++;
            Load += weight;
            return true;
        }
        public void UnloadInto(int[] stock)
        {
            for (int i = 0; i < Counts.Length; i++) { stock[i] += Counts[i]; Counts[i] = 0; }
            Count = Load = 0;
        }
    }

    internal sealed class Machine
    {
        public readonly string Name;
        public readonly string Metal;
        public readonly Dictionary<string, int> Inputs = new Dictionary<string, int>();
        public int X = -1, Z, ScrapId = -1;
        public bool Installed => X >= 0;
        public bool Starter, UseStorage;
        public Recipe Selected, Working;
        public float Remaining;
        public Machine(string name, string metal = null) { Name = name; Metal = metal; }
    }

    internal sealed class Belt
    {
        public int From = -1, To, ScrapId = -1, Amount;
        public bool Connected => From >= 0;
        public string Item;
        public float Elapsed, Duration;
    }

    internal sealed class SalvageEconomy
    {
        public const int Width = 5, Depth = 4;
        public const float Step = .25f;
        public readonly int[] Stock = new int[Catalog.Scrap.Length];
        public readonly Dictionary<string, int> Inventory = new Dictionary<string, int>();
        public readonly Machine[] Machines;
        public readonly Belt[] Belts = new Belt[28];
        public readonly int[] Deployed = { -1, -1, -1, -1 };
        public readonly int[] AutoReport = new int[6];
        private readonly double[,] autoFractions = new double[4, Catalog.Scrap.Length];
        private readonly int[,] purchases = new int[6, 9];
        private readonly int[] levels = new int[9];
        private readonly int[] nextScrap, nextOutput;
        public int Tier { get; private set; } = 1;
        public int Planet { get; private set; } = 1;
        public int Tool { get; private set; }
        public int SurveyPlanet { get; private set; }
        public bool ShipReady { get; private set; }
        public bool Launched { get; private set; }
        public Recipe Project { get; private set; }
        private int projectStation = -1, projectPlanet;
        public float ProjectLeft { get; private set; }
        public int Revision { get; private set; }
        public Gear Gear => Catalog.Tools[Tool];
        public float Power => Gear.Power * (1 + .15f * levels[0]);
        public float Speed => Gear.Speed * (1 + .08f * levels[1]);
        public float Endurance => Gear.Battery * (1 + .15f * levels[2]);
        public int Capacity => (int)Math.Round(Gear.Capacity * (1 + .25f * levels[3]));

        public SalvageEconomy()
        {
            var slots = new List<Machine> { new Machine("기본 저장고") };
            foreach (string metal in Catalog.Metals) slots.Add(new Machine(metal + " 분해기", metal));
            for (int i = 0; i < 3; i++)
                foreach (string kind in new[] { "가공기", "제작기", "조립기" }) slots.Add(new Machine(kind));
            foreach (string metal in Catalog.Metals) slots.Add(new Machine(metal + " 분해기", metal));
            Machines = slots.ToArray();
            nextScrap = new int[Machines.Length];
            nextOutput = new int[Machines.Length];
            for (int i = 0; i < Belts.Length; i++) Belts[i] = new Belt();
            for (int i = 0; i < 3; i++)
            {
                Machines[i].Starter = true;
                Machines[i].X = i == 0 ? 0 : 1;
                Machines[i].Z = i == 1 ? 2 : i == 2 ? 0 : 1;
                if (i > 0) ToggleBelt(0, i);
            }
        }

        public static int Amount(Dictionary<string, int> bin, string item) => bin.TryGetValue(item, out int n) ? n : 0;
        private static void Add(Dictionary<string, int> bin, string item, int delta)
        {
            int amount = Amount(bin, item) + delta;
            if (amount == 0) bin.Remove(item); else bin[item] = amount;
        }
        public bool CanPay(Cost[] costs)
        {
            foreach (Cost c in costs) if (Amount(Inventory, c.Item) < c.Count) return false;
            return true;
        }
        private void Pay(Cost[] costs)
        {
            foreach (Cost c in costs) Add(Inventory, c.Item, -c.Count);
            Revision++;
        }

        public int ScrapCount() { int n = 0; foreach (int qty in Stock) n += qty; return n; }
        public void ChoosePlanet(int change) { Planet = (Planet - 1 + change + Tier) % Tier + 1; Revision++; }
        public void BeginSurvey() => SurveyPlanet = Planet;
        public int EndSurvey() { int n = AutoReport[Planet - 1]; AutoReport[Planet - 1] = 0; SurveyPlanet = 0; return n; }

        public int UpgradeLevel(int index) => purchases[Tier - 1, index];
        public Cost[] UpgradeBill(int index)
        {
            int n = UpgradeLevel(index);
            if (n >= 3) return null;
            if (index != 4) return Catalog.UpgradeCosts[(Tier - 1) * 3 + n];
            return Tier >= 2 ? Catalog.AutomationCosts[(Tier - 2) * 3 + n] : null;
        }
        public bool BuyUpgrade(int index)
        {
            var cost = UpgradeBill(index);
            if (cost == null || !CanPay(cost) || (index == 4 && Array.TrueForAll(Deployed, p => p < 0))) return false;
            Pay(cost); purchases[Tier - 1, index]++; levels[index]++; return true;
        }

        public float AutomationPower(int bot) => Catalog.Collectors[bot].Power * (1 + .15f * levels[4]);
        public bool Assign(int bot)
        {
            if (Deployed[bot] < 0 || Deployed[bot] == Planet) return false;
            Deployed[bot] = Planet;
            Revision++;
            return true;
        }
        public void AutoCollect(int bot, int id)
        {
            int planet = Deployed[bot];
            if (planet < 1 || Catalog.Scrap[id].Tier != planet || Catalog.Scrap[id].Power > AutomationPower(bot)) return;
            Stock[id]++; AutoReport[planet - 1]++; Revision++;
        }

        private void AdvanceAutomation()
        {
            for (int bot = 0; bot < Deployed.Length; bot++)
            {
                int planet = Deployed[bot];
                if (planet < 1 || planet == SurveyPlanet) continue;
                float power = AutomationPower(bot);
                int yieldWeight = 0;
                foreach (Scrap s in Catalog.Scrap)
                    if (s.Tier == planet && s.Power <= power) yieldWeight += s.Chance * s.Yield;
                if (yieldWeight == 0) continue;
                // shortcut: provisional raw units per minute, replace with measured unattended surface runs after playtesting.
                int rate = bot == 0 ? 30 : bot == 1 ? 90 : bot == 2 ? 180 : 360;
                for (int id = 0; id < Stock.Length; id++)
                {
                    Scrap s = Catalog.Scrap[id];
                    if (s.Tier != planet || s.Power > power) continue;
                    autoFractions[bot, id] += Step * rate / 60.0 * s.Chance / yieldWeight;
                    while (autoFractions[bot, id] >= 1) { autoFractions[bot, id]--; AutoCollect(bot, id); }
                }
            }
        }

        public int At(int x, int z) => Array.FindIndex(Machines, m => m.Installed && m.X == x && m.Z == z);
        public bool CanBuild(int i)
        {
            Machine m = Machines[i];
            if (m.Installed) return false;
            if (m.Starter) return true;
            Recipe bill = Catalog.Find(m.Name);
            return bill != null && bill.Tier <= Tier && CanPay(bill.Costs);
        }
        public bool Move(int i, int x, int z)
        {
            if (i < 0 || i >= Machines.Length || x < 0 || z < 0 || x >= Width || z >= Depth || At(x, z) >= 0) return false;
            Machine m = Machines[i];
            bool newlyInstalled = !m.Installed;
            if (newlyInstalled)
            {
                if (!CanBuild(i)) return false;
                if (!m.Starter) Pay(Catalog.Find(m.Name).Costs);
                m.Selected = Array.Find(Catalog.Recipes, r => r.Continuous && r.Station == m.Name && r.Tier <= Tier);
            }
            m.X = x;
            m.Z = z;
            if (newlyInstalled && m.Metal != null) ToggleBelt(0, i);
            Revision++; return true;
        }

        private bool Accepts(int from, int to)
        {
            Machine a = Machines[from], b = Machines[to];
            if (from == to || !a.Installed || !b.Installed) return false;
            if (from == 0) return b.Metal != null;
            string item = a.Metal ?? a.Selected?.Product;
            return b.Selected != null && Array.Exists(b.Selected.Costs, c => c.Item == item);
        }
        public bool ToggleBelt(int from, int to)
        {
            Belt belt = Array.Find(Belts, b => b.Connected && b.From == from && b.To == to);
            if (belt != null) Disconnect(belt);
            else
            {
                if (!Accepts(from, to)) return false;
                belt = Array.Find(Belts, b => !b.Connected);
                if (belt == null) return false;
                belt.From = from; belt.To = to;
            }
            Revision++; return true;
        }
        private void Disconnect(Belt belt)
        {
            if (belt.Amount > 0)
            {
                if (belt.ScrapId >= 0) Stock[belt.ScrapId] += belt.Amount;
                else Add(Inventory, belt.Item, belt.Amount);
            }
            belt.From = -1; belt.Amount = 0; belt.ScrapId = -1;
        }
        private void ClearInputs(Machine m)
        {
            foreach (var pair in m.Inputs) Add(Inventory, pair.Key, pair.Value);
            m.Inputs.Clear();
            if (m.Working != null) foreach (Cost c in m.Working.Costs) Add(Inventory, c.Item, c.Count);
            m.Working = null; m.Remaining = 0;
        }
        public bool Configure(int slot, Recipe recipe)
        {
            Machine m = Machines[slot];
            if (!m.Installed || !recipe.Continuous || recipe.Station != m.Name || recipe.Tier > Tier) return false;
            if (m.Selected == recipe) return true;
            ClearInputs(m); m.Selected = recipe;
            foreach (Belt b in Belts)
                if (b.Connected && (b.From == slot || b.To == slot) && !Accepts(b.From, b.To)) Disconnect(b);
            Revision++; return true;
        }
        public bool Pack(int slot)
        {
            Machine m = Machines[slot];
            if (slot == 0 || !m.Installed || slot == projectStation) return false;
            foreach (Belt b in Belts) if (b.Connected && (b.From == slot || b.To == slot)) Disconnect(b);
            ClearInputs(m);
            if (m.ScrapId >= 0) Stock[m.ScrapId]++;
            m.ScrapId = -1; m.X = -1; m.Selected = null; m.UseStorage = false;
            if (!m.Starter) foreach (Cost c in Catalog.Find(m.Name).Costs) Add(Inventory, c.Item, c.Count);
            Revision++; return true;
        }

        public bool AvailableProject(Recipe r)
        {
            if (r.Tier > Tier) return false;
            if (r.Kind == "개인 장비") return Array.FindIndex(Catalog.Tools, g => g.Name == r.Product) > Tool;
            if (r.Kind == "자동화 장비") return Deployed[Array.FindIndex(Catalog.Collectors, g => g.Name == r.Product)] < 0;
            return (r.Kind == "항행" || r.Kind == "귀환") && r.Tier == Tier && !ShipReady;
        }
        public bool Order(Recipe r)
        {
            if (Project != null || !AvailableProject(r) || !CanPay(r.Costs)) return false;
            int slot = Array.FindIndex(Machines, m => m.Installed && m.Name == "조립기");
            if (slot < 0) return false;
            Pay(r.Costs); Project = r; projectPlanet = Planet; projectStation = slot; ProjectLeft = r.Seconds; return true;
        }
        private void CompleteProject()
        {
            if (Project.Kind == "항행") Tier++;
            else if (Project.Kind == "귀환") ShipReady = true;
            else if (Project.Kind == "개인 장비") Tool = Array.FindIndex(Catalog.Tools, g => g.Name == Project.Product);
            else Deployed[Array.FindIndex(Catalog.Collectors, g => g.Name == Project.Product)] = projectPlanet;
            Project = null; projectStation = -1; Revision++;
        }
        public bool Launch() { if (!ShipReady || Launched) return false; Launched = true; return true; }

        private bool TrySend(int from, string item, int n)
        {
            bool connected = false;
            for (int offset = 0; offset < Belts.Length; offset++)
            {
                int index = (nextOutput[from] + offset) % Belts.Length;
                Belt b = Belts[index];
                if (!b.Connected || b.From != from || !Accepts(from, b.To)) continue;
                connected = true;
                if (b.Amount > 0 && b.Item != item) continue;
                nextOutput[from] = (index + 1) % Belts.Length;
                if (b.Amount > 0) b.Amount += n;
                else Dispatch(b, item, n, -1);
                return true;
            }
            if (connected) return false;
            Add(Inventory, item, n);
            return true;
        }
        private void Dispatch(Belt b, string item, int n, int id)
        {
            b.Amount = n; b.Item = item; b.ScrapId = id; b.Elapsed = 0;
            Machine a = Machines[b.From], dest = Machines[b.To];
            b.Duration = .5f + .15f * (Math.Abs(a.X - dest.X) + Math.Abs(a.Z - dest.Z));
        }
        private void Transport(Belt b)
        {
            if (!b.Connected) return;
            Machine dest = Machines[b.To];
            if (b.Amount > 0)
            {
                b.Elapsed += Step;
                if (b.Elapsed < b.Duration) return;
                if (b.ScrapId >= 0) { dest.ScrapId = b.ScrapId; dest.Remaining = 1; }
                else Add(dest.Inputs, b.Item, b.Amount);
                b.Amount = 0; b.ScrapId = -1; Revision++;
            }
            if (b.From != 0 || dest.ScrapId >= 0) return;
            for (int i = 0; i < Stock.Length; i++)
            {
                int id = (i + nextScrap[b.To]) % Stock.Length;
                if (Stock[id] == 0 || Catalog.Scrap[id].Metal != dest.Metal) continue;
                nextScrap[b.To] = (id + 1) % Stock.Length; Stock[id]--; Dispatch(b, null, 1, id); Revision++; break;
            }
        }
        private void Produce(int slot)
        {
            Machine m = Machines[slot];
            if (!m.Installed) return;
            if (m.Metal != null)
            {
                if (m.ScrapId < 0) return;
                m.Remaining -= Step * (1 + .2f * levels[5]);
                if (m.Remaining <= 0 && TrySend(slot, m.Metal, Catalog.Scrap[m.ScrapId].Yield)) { m.ScrapId = -1; Revision++; }
                return;
            }
            if (slot == projectStation && m.Working == null)
            {
                ProjectLeft -= Step * (1 + .2f * levels[8]);
                if (ProjectLeft <= 0) CompleteProject();
                return;
            }
            Recipe r = m.Selected;
            if (r == null) return;
            if (m.Working == null)
            {
                foreach (Cost c in r.Costs)
                    if (Amount(m.Inputs, c.Item) + (m.UseStorage ? Amount(Inventory, c.Item) : 0) < c.Count) return;
                foreach (Cost c in r.Costs)
                {
                    int local = Math.Min(Amount(m.Inputs, c.Item), c.Count);
                    Add(m.Inputs, c.Item, -local); Add(Inventory, c.Item, local - c.Count);
                }
                m.Working = r; m.Remaining = r.Seconds; Revision++;
            }
            int speedIndex = m.Name == "가공기" ? 6 : m.Name == "제작기" ? 7 : 8;
            m.Remaining -= Step * (1 + .2f * levels[speedIndex]);
            if (m.Remaining <= 0 && TrySend(slot, r.Product, 1)) { m.Working = null; Revision++; }
        }
        public void Tick()
        {
            if (Launched) return;
            AdvanceAutomation();
            foreach (Belt b in Belts) Transport(b);
            for (int i = 1; i < Machines.Length; i++) Produce(i);
        }
    }
}
