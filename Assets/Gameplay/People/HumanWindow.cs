using System.Collections.Generic;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GreatVoyage.People
{
    internal sealed class HumanWindow
    {
        private readonly List<Human> roster = new();
        private readonly Ships.ShipInstance ship;
        private readonly HumanRegistry population;
        private readonly HumanView view;
        private System.IDisposable pause;
        private int index, page, offset;
        private readonly Dictionary<CrewAffiliation, WorkingType> changes = new();
        private static readonly WorkingType[] duties = (WorkingType[])System.Enum.GetValues(typeof(WorkingType));

        internal bool IsOpen => pause != null;

        internal HumanWindow(ZoneSceneLoader zones)
        {
            ship = zones.Ship;
            population = zones.Population;
            view = new HumanView(zones.Player);
        }

        internal void Open()
        {
            roster.Add(population.Player);
            roster.AddRange(population.People.Where(person => population.ShipOf(person) == ship));
            index = page = offset = 0;
            pause = GameTime.Pause(PauseType.ManagementUI);
            Draw();
        }

        internal void Close()
        {
            if (!IsOpen)
                return;
            foreach (var change in changes)
            {
                if (population.AffiliationOf(change.Key.Human) == change.Key)
                    change.Key.MainWork = change.Value;
            }
            changes.Clear();
            pause.Dispose();
            pause = null;
            roster.Clear();
            view.Hide();
        }

        internal void Destroy() => view.Destroy();

        internal bool Continue()
        {
            var keys = Keyboard.current;
            if (keys == null || keys.escapeKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame ||
                index > 0 && population.ShipOf(roster[index]) != ship)
                return false;

            int direction = keys.rightArrowKey.wasPressedThisFrame ? 1 : keys.leftArrowKey.wasPressedThisFrame ? -1 : 0;
            if (direction != 0)
            {
                index = (index + direction + roster.Count) % roster.Count;
                if (index > 0 && population.ShipOf(roster[index]) != ship)
                    return false;
                offset = 0;
            }
            else if (index > 0 && page == 0 &&
                (keys.leftBracketKey.wasPressedThisFrame || keys.rightBracketKey.wasPressedThisFrame ||
                keys.backspaceKey.wasPressedThisFrame))
            {
                var role = population.AffiliationOf(roster[index]);
                int step = keys.leftBracketKey.wasPressedThisFrame ? -1 : 1;
                int selected = System.Array.IndexOf(duties, Duty(role));
                changes[role] = keys.backspaceKey.wasPressedThisFrame ? WorkingType.None :
                    duties[(selected + step + duties.Length) % duties.Length];
            }
            else if (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame)
            {
                page = 1 - page;
                offset = 0;
            }
            else if (keys.pageDownKey.wasPressedThisFrame || keys.pageUpKey.wasPressedThisFrame)
            {
                offset += keys.pageDownKey.wasPressedThisFrame ? 1 : -1;
            }
            else
                return true;
            Draw();
            return true;
        }

        private WorkingType Duty(CrewAffiliation role) =>
            changes.TryGetValue(role, out var type) ? type : role.MainWork;

        private static string Join(IEnumerable<string> items) => string.Join(", ", items.DefaultIfEmpty("없음"));

        private static string Work(WorkingType type) => type switch
        {
            WorkingType.Fishing => "낚시", WorkingType.Repair => "수리", WorkingType.Cleaning => "청소",
            WorkingType.Cooking => "조리", WorkingType.Steering => "조타", WorkingType.Cannon => "포격",
            WorkingType.Transport => "운반", WorkingType.None => "미지정", _ => type.ToString()
        };

        private void Draw()
        {
            var person = roster[index];
            var role = population.AffiliationOf(person);
            string rank = role == null ? "선장" : role.RankId ?? "선원";
            var member = ship.Crew.Members.FirstOrDefault(m => m.Human == person);
            string number = member == null ? "" : $"#{member.Id}  ";
            var title = $"{index + 1} / {roster.Count}     {number}{person.Name}    ·    {rank}";
            var left = new List<string>();
            var right = new List<string>();
            string leftTitle, rightTitle;
            if (page == 0)
            {
                leftTitle = "인물 정보";
                rightTitle = "현재 상태";
                var stats = person.Abilities;
                left.Add($"{(person.Gender == Gender.Female ? "여성" : "남성")}    {person.Age}세    ·    출신  {person.OriginPortId}");
                left.Add($"힘  {stats.Strength}     손재주  {stats.Dexterity}     지능  {stats.Intelligence}");
                if (role != null)
                {
                    string personality = person.Personality switch
                    {
                        PersonalityType.Diligent => "근면함",
                        PersonalityType.FreeSpirited => "자유분방함",
                        _ => person.Personality.ToString()
                    };
                    left.Add($"성격    {personality}");
                    left.Add("주 업무    " + Work(Duty(role)) + (Duty(role) == role.MainWork ? "" : "  (닫을 때 적용)"));
                    right.Add("[ / ]  주 업무 변경    Backspace  해제");
                    left.Add("주특기    " + Join(person.Expertises.Select(Work)));
                    left.Add("특성    " + Join(person.Traits.Select(t => t.DisplayName)));
                    left.Add("선호    " + Join(person.IngredientPreferences.Likes.Select(i => i.DisplayName)));
                    left.Add("비선호    " + Join(person.IngredientPreferences.Dislikes.Select(i => i.DisplayName)));
                    var needs = person.Needs;
                    right.Add($"체력    {person.Health:0.#} / {stats.MaxHealth}      행복도    {person.Happiness:0.#}");
                    right.Add($"허기    {needs.Hunger:0.#}      피로    {needs.Fatigue:0.#}");
                    right.Add($"용변    {needs.Bladder:0.#}      씻기    {needs.Hygiene:0.#}      오락    {needs.Recreation:0.#}");
                    right.Add("욕구가 높을수록 해소가 시급합니다.");
                    right.Add("");
                    right.Add(member != null ? "승선 중" : "하선 중");
                }
                else
                    right.Add("플레이어  ·  생활 욕구 없음");
                offset = 0;
            }
            else
            {
                var bag = person.Inventory;
                leftTitle = $"소지품    {bag.Occupied} / {bag.Capacity}";
                for (int i = 0; i < bag.Capacity; i++)
                {
                    var stack = bag[i];
                    if (!stack.IsEmpty)
                        left.Add($"{i + 1:00}    {bag.Catalog[stack.ItemIndex].DisplayName}    × {stack.Count}");
                }
                if (left.Count == 0)
                    left.Add("소지품 없음");
                rightTitle = "공개 항해 경력";
                right.Add($"고용 전    {person.Career.PriorVoyages}회");
                foreach (var entry in person.Career.History.Where(e => !e.IsPrivate).OrderByDescending(e => e.Voyage.Arrival))
                {
                    var v = entry.Voyage;
                    right.Add($"{v.Origin} → {v.Destination}   ·   {entry.RankId ?? "미지정"}   ·   {v.Result}");
                }
                if (right.Count == 1)
                    right.Add("공개 승선 기록 없음");
            }
            int pages = (Mathf.Max(left.Count, right.Count) + 7) / 8;
            offset = Mathf.Clamp(offset, 0, pages - 1);
            view.Show(title, leftTitle, rightTitle, left, right, offset, pages);
        }
    }
}
