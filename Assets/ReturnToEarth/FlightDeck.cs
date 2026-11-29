using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReturnToEarth
{
    internal sealed class FlightDeck : MonoBehaviour
    {
        private enum Page { Cargo, Build, Equipment, Navigation, Station, Recipes }
        [SerializeField] private EventSystem events;
        [SerializeField] private GraphicRaycaster raycaster;
        [SerializeField] private GameObject bar, window, ending;
        [SerializeField] private Text destination, notice, title, pageNumber, empty;
        [SerializeField] private Text[] names, notes;
        [SerializeField] private Button[] rows;
        [SerializeField] private Button previous, next, previousPlanet, nextPlanet;
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private readonly List<Entry> entries = new List<Entry>();
        private PointerEventData pointer;
        private OutpostGame game;
        private SalvageEconomy sim;
        private Page page;
        private int sheet, station, lastRevision = -1, lastSecond = -1;
        private float refreshTime, noticeTime;
        private string hint = "";
        public bool WindowOpen => window.activeSelf;

        private sealed class Entry
        {
            public string Name, Note;
            public Action Select;
        }
        public void Initialize(OutpostGame controller, SalvageEconomy run)
        {
            game = controller; sim = run; pointer = new PointerEventData(events);
            Debug.Assert(rows.Length == names.Length && rows.Length == notes.Length && rows.Length > 0, this);
            Close(); Refresh(1);
        }
        public bool OverUI(Vector2 position)
        {
            pointer.position = position; hits.Clear(); raycaster.Raycast(pointer, hits); return hits.Count > 0;
        }
        public void Hint(string value) { hint = value; notice.text = value; noticeTime = 0; }
        public void Notify(string value) { notice.text = value; noticeTime = 2.5f; }
        public void Close() { window.SetActive(false); Hint(""); }
        public void Open(int index)
        {
            game.Cancel(); page = (Page)index; sheet = 0; window.SetActive(true); Draw();
        }
        public void Inspect(int slot) { station = slot; Open((int)Page.Station); }
        public void Turn(int delta) { sheet += delta; Draw(); }
        public void Destination(int delta) { sim.ChoosePlanet(delta); Refresh(1); }
        public void Select(int row)
        {
            int index = sheet * rows.Length + row;
            if (!WindowOpen || index < 0 || index >= entries.Count) return;
            entries[index].Select?.Invoke();
            if (WindowOpen) Draw();
        }
        public void ShowEnding() { Close(); bar.SetActive(false); notice.text = ""; ending.SetActive(true); }
        public void Refresh(float dt)
        {
            if (noticeTime > 0 && (noticeTime -= dt) <= 0) notice.text = hint;
            refreshTime -= dt;
            if (refreshTime > 0) return;
            refreshTime = .25f;
            destination.text = Catalog.Planets[sim.Planet - 1];
            previousPlanet.gameObject.SetActive(sim.Tier > 1); nextPlanet.gameObject.SetActive(sim.Tier > 1);
            if (WindowOpen && (lastRevision != sim.Revision || lastSecond != Mathf.CeilToInt(sim.ProjectLeft))) Draw();
        }
        private void Add(string name, string note, Action select = null) =>
            entries.Add(new Entry { Name = name, Note = note, Select = select });
        private string Price(Cost[] costs)
        {
            return string.Join("   ·   ", Array.ConvertAll(costs, c => $"{c.Item} {SalvageEconomy.Amount(sim.Inventory, c.Item)}/{c.Count}"));
        }
        private void Draw()
        {
            lastRevision = sim.Revision;
            lastSecond = Mathf.CeilToInt(sim.ProjectLeft);
            entries.Clear();
            switch (page)
            {
                case Page.Cargo:
                    title.text = "화물 보관함";
                    for (int i = 0; i < sim.Stock.Length; i++) if (sim.Stock[i] > 0) Add(Catalog.Scrap[i].Name, sim.Stock[i] + "개   ·   분해 대기");
                    foreach (var p in sim.Inventory) if (p.Value > 0) Add(p.Key, p.Value + "개");
                    break;
                case Page.Build:
                    title.text = "설비 건설";
                    var listed = new HashSet<string>();
                    for (int i = 1; i < sim.Machines.Length; i++)
                    {
                        int slot = i; Machine m = sim.Machines[i]; Recipe cost = Catalog.Find(m.Name);
                        if (m.Installed || cost.Tier > sim.Tier || !listed.Add(m.Name)) continue;
                        Add(m.Name, m.Starter ? "보유 설비" : Price(cost.Costs), sim.CanBuild(i) ? () => game.Place(slot) : (Action)null);
                    }
                    break;
                case Page.Equipment: Equipment(); break;
                case Page.Navigation:
                    title.text = "항행";
                    if (sim.ShipReady) Add("지구로 귀환", "수리 완료", game.Launch);
                    else
                    {
                        foreach (Recipe r in Catalog.Recipes)
                            if ((r.Kind == "항행" || r.Kind == "귀환") && r.Tier == sim.Tier) Project(r);
                    }
                    break;
                case Page.Station: StationMenu(); break;
                case Page.Recipes:
                    title.text = sim.Machines[station].Name + "  /  생산품";
                    foreach (Recipe r in Catalog.Recipes)
                    {
                        if (!r.Continuous || r.Station != sim.Machines[station].Name || r.Tier > sim.Tier) continue;
                        Add(r.Product, Price(r.Costs), () => { sim.Configure(station, r); game.Rebuild(); Inspect(station); });
                    }
                    break;
            }

            sheet = Mathf.Clamp(sheet, 0, Mathf.Max(0, (entries.Count - 1) / rows.Length));
            int pages = Mathf.Max(1, (entries.Count + rows.Length - 1) / rows.Length);
            previous.gameObject.SetActive(pages > 1); next.gameObject.SetActive(pages > 1);
            previous.interactable = sheet > 0; next.interactable = sheet + 1 < pages;
            pageNumber.text = pages > 1 ? $"{sheet + 1} / {pages}" : "";
            empty.text = entries.Count == 0 ? (page == Page.Cargo ? "보관 중인 화물 없음" : "추가할 설비 없음") : "";
            for (int i = 0; i < rows.Length; i++)
            {
                int index = sheet * rows.Length + i;
                rows[i].gameObject.SetActive(index < entries.Count);
                if (index >= entries.Count) continue;
                Entry e = entries[index]; names[i].text = e.Name; notes[i].text = e.Note;
                rows[i].interactable = e.Select != null;
            }
        }
        private void StationMenu()
        {
            Machine m = sim.Machines[station]; title.text = m.Name;
            if (station == 0) Add("화물 확인", "", () => Open((int)Page.Cargo));
            else if (m.Metal == null)
            {
                Add("생산품", m.Selected?.Product ?? "선택", () => Open((int)Page.Recipes));
                Add("보관함에서 재료 공급", m.UseStorage ? "켜짐" : "꺼짐", () => m.UseStorage = !m.UseStorage);
            }
            else Add("분해", m.ScrapId < 0 ? "입고 대기" : Catalog.Scrap[m.ScrapId].Name);
            Add("컨베이어 연결", "같은 연결을 선택하면 분리", () => game.Link(station));
            Add("재배치", "", () => game.Place(station));
            if (station > 0) Add("철거", m.Starter ? "설비 회수" : "건설 재료 반환", () => { if (sim.Project != null && m.Name == "조립기") Notify("제작 중인 조립기를 확인하세요"); game.Pack(station); });
        }
        private void Project(Recipe r)
        {
            bool assembler = Array.Exists(sim.Machines, m => m.Installed && m.Name == "조립기");
            string note = sim.Project != null ? $"{sim.Project.Product}  ·  {Mathf.CeilToInt(sim.ProjectLeft)}초" :
                !assembler ? "조립기 건설 필요" : Price(r.Costs);
            Add(r.Product, note, assembler && sim.Project == null && sim.CanPay(r.Costs) ? () => sim.Order(r) : (Action)null);
        }
        private void Equipment()
        {
            title.text = sim.Gear.Name;
            for (int i = 0; i < 4; i++) Upgrade(i, Catalog.Upgrades[i]);
            foreach (Recipe r in Catalog.Recipes)
                if ((r.Kind == "개인 장비" || r.Kind == "자동화 장비") && sim.AvailableProject(r)) Project(r);
            bool hasBot = false;
            for (int i = 0; i < sim.Deployed.Length; i++)
            {
                if (sim.Deployed[i] < 0) continue;
                int bot = i; hasBot = true;
                Add(Catalog.Collectors[i].Name, Catalog.Planets[sim.Deployed[i] - 1] + (sim.Deployed[i] != sim.Planet ? "   →   " + Catalog.Planets[sim.Planet - 1] : "   ·   운용 중"),
                    sim.Deployed[i] != sim.Planet ? () => sim.Assign(bot) : (Action)null);
            }
            if (hasBot) Upgrade(4, "자동 장비 흡입력");
            string[] works = { "분해", "가공", "제작", "조립" };
            for (int i = 0; i < works.Length; i++) Upgrade(5 + i, works[i] + " 속도");
        }
        private void Upgrade(int id, string name)
        {
            int level = sim.UpgradeLevel(id);
            if (level == 3) { Add(name, "강화 완료"); return; }
            var cost = sim.UpgradeBill(id);
            Add(name + "  " + (level + 1) + "단계", Price(cost), sim.CanPay(cost) ? () => sim.BuyUpgrade(id) : (Action)null);
        }
    }
}
