using System;
using System.Linq;

namespace ReturnToEarth
{
    // Run outside Unity with GameCatalog.cs and SalvageEconomy.cs.
    internal static class SalvageEconomyChecks
    {
        private static void Check(bool valid, string contract)
        {
            if (!valid) throw new InvalidOperationException(contract);
        }

        private static void Until(SalvageEconomy sim, Func<bool> done)
        {
            for (int i = 0; i < 200000 && !done(); i++) sim.Tick();
            Check(done(), "Production stalled");
        }

        private static void LayoutAndCargo()
        {
            var sim = new SalvageEconomy();
            for (int tier = 1; tier <= 6; tier++)
            {
                var field = Catalog.Scrap.Where(s => s.Tier == tier).ToArray();
                Check(field.Length == 5 && field.Sum(s => s.Chance) == 100, "Invalid landing table");
                Check(field.All(s => s.Weight > 0 && s.Mesh >= 0 && s.Mesh < 17), "Invalid surface item");
            }
            var load = new SurveyLoad(2);
            float initialPower = sim.Power;
            Check(!load.TryCollect(Array.FindIndex(Catalog.Scrap, s => s.Weight == 3)), "Hold overflow");
            Check(load.TryCollect(0) && load.TryCollect(1) && load.Full && !load.TryCollect(0), "Capacity");
            load.UnloadInto(sim.Stock);
            load.UnloadInto(sim.Stock);
            Check(sim.ScrapCount() == 2 && sim.Power == initialPower, "Unload exactly once, no field growth");
            sim.Tick();
            Check(sim.ToggleBelt(0, 1) && sim.Stock[1] == 1, "Disconnect restores reserved iron");
            sim.Stock[0] = 0;
            Until(sim, () => SalvageEconomy.Amount(sim.Inventory, "구리") == 1);
            Check(!sim.BuyUpgrade(0) && sim.Power == initialPower, "Cannot spend missing materials");
            Check(sim.Move(1, 4, 3) && !sim.Belts.Any(b => b.Connected && b.From == 0 && b.To == 1),
                "Moving a machine preserves a disconnected line");
        }

        private static int Build(SalvageEconomy sim, string name)
        {
            int existing = Array.FindIndex(sim.Machines, m => m.Name == name && m.Installed);
            if (existing >= 0) return existing;
            Recipe recipe = Catalog.Find(name);
            foreach (Cost c in recipe.Costs) Supply(sim, c.Item, c.Count);
            int slot = Array.FindIndex(sim.Machines, m => m.Name == name && !m.Installed);
            for (int z = 0; z < SalvageEconomy.Depth; z++)
                for (int x = 0; x < SalvageEconomy.Width; x++)
                    if (sim.Move(slot, x, z)) return slot;
            throw new InvalidOperationException("Cannot build " + name);
        }

        // Only raw field pickups are supplied by the fixture. All intermediate items run through machines.
        private static void Supply(SalvageEconomy sim, string item, int count)
        {
            int have = SalvageEconomy.Amount(sim.Inventory, item);
            if (have >= count) return;
            if (Array.IndexOf(Catalog.Metals, item) >= 0)
            {
                Build(sim, item + " 분해기");
                int id = Array.FindIndex(Catalog.Scrap, s => s.Metal == item && s.Tier <= sim.Tier && s.Power <= sim.Power);
                Check(id >= 0, "Accessible field resource for " + item);
                sim.Stock[id] += (count - have + Catalog.Scrap[id].Yield - 1) / Catalog.Scrap[id].Yield;
                Until(sim, () => SalvageEconomy.Amount(sim.Inventory, item) >= count);
                return;
            }

            Recipe recipe = Catalog.Find(item);
            Check(recipe != null && recipe.Tier <= sim.Tier, "Unlocked recipe for " + item);
            int slot = Build(sim, recipe.Station);
            foreach (Cost c in recipe.Costs) Supply(sim, c.Item, c.Count * (count - have));
            Check(sim.Configure(slot, recipe), "Configure " + item);
            sim.Machines[slot].UseStorage = true;
            Until(sim, () => SalvageEconomy.Amount(sim.Inventory, item) >= count);
            sim.Machines[slot].UseStorage = false;
        }

        private static void ConnectedOutput()
        {
            var sim = new SalvageEconomy();
            int press = Build(sim, "가공기");
            Check(sim.Configure(press, Catalog.Find("철판")) && sim.ToggleBelt(1, press), "Connect iron to press");
            int ironBefore = SalvageEconomy.Amount(sim.Inventory, "철");
            sim.Stock[1] = 6;
            Until(sim, () => SalvageEconomy.Amount(sim.Inventory, "철판") == 3);
            Check(SalvageEconomy.Amount(sim.Inventory, "철") == ironBefore, "Connected output stays on the line");
            Check(sim.ToggleBelt(1, press), "Disconnect output");
            sim.Stock[1] = 2;
            Until(sim, () => SalvageEconomy.Amount(sim.Inventory, "철") == ironBefore + 2);
        }

        private static void Commission(SalvageEconomy sim, Recipe project)
        {
            Build(sim, "조립기");
            foreach (Cost c in project.Costs) Supply(sim, c.Item, c.Count);
            Check(sim.Order(project) && !sim.Order(project), "One funded commission at a time");
            Until(sim, () => sim.Project == null);
        }

        private static void ReturnFlight()
        {
            var sim = new SalvageEconomy();
            for (int tier = 1; tier <= 6; tier++)
            {
                Check(sim.Tier == tier, "Cumulative navigation");
                while (sim.Planet != tier) sim.ChoosePlanet(1);
                foreach (Recipe r in Catalog.Recipes)
                    if (r.Tier == tier && r.Kind == "개인 장비") Commission(sim, r);
                if (tier == 2)
                {
                    Commission(sim, Catalog.Find("로봇청소기"));
                    int bot = 0;
                    sim.ChoosePlanet(-1);
                    Check(sim.Assign(bot), "Reassign collector");
                    sim.BeginSurvey();
                    for (int i = 0; i < 500; i++) sim.Tick();
                    Check(sim.AutoReport[0] == 0, "No mean-rate payout on occupied planet");
                    sim.AutoCollect(bot, 0);
                    Check(sim.EndSurvey() == 1 && sim.AutoReport[0] == 0, "Report once");
                    Until(sim, () => sim.AutoReport[0] > 0);
                    sim.ChoosePlanet(1);
                }
                Recipe navigation = Array.Find(Catalog.Recipes, r => r.Tier == tier && (r.Kind == "항행" || r.Kind == "귀환"));
                Commission(sim, navigation);
            }
            Check(sim.ShipReady && sim.Launch() && !sim.Launch(), "End of return flight");
        }

        public static void Main()
        {
            LayoutAndCargo();
            ConnectedOutput();
            ReturnFlight();
            Console.WriteLine("Passed six-planet production, equipment, automation, and return-flight checks.");
        }
    }
}
