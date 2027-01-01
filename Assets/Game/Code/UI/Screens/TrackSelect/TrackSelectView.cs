using System.Collections.Generic;
using F1Game.UI.Navigation;
using F1Game.UI.Widgets;
using TMPro;
using UnityEngine;

namespace F1Game.UI.Screens.TrackSelect
{
    public class TrackSelectView : ScreenView
    {
        public const string Id = "quick-race-track-select";

        [SerializeField] TMP_Text header;
        [SerializeField] RectTransform rowContainer;
        [SerializeField] ThemedButton rowTemplate;
        [SerializeField] ThemedButton backButton;

        readonly List<ThemedButton> rows = new List<ThemedButton>();

        public ThemedButton BackButton => backButton;
        public event System.Action<int> RowActivated;

        const int PageSize = 6;
        int page;
        IReadOnlyList<TrackCardModel> tracks;
        [SerializeField] ThemedButton previous, next;
        [SerializeField] TMP_Text counter;

        public void Bind(TMP_Text headerText, RectTransform container, ThemedButton template, ThemedButton back,
            ThemedButton prevPage = null, ThemedButton nextPage = null, TMP_Text pageText = null)
        {
            previous = prevPage;
            next = nextPage;
            counter = pageText;
            if (previous != null) previous.Clicked += () => ShowPage(page - 1);
            if (next != null) next.Clicked += () => ShowPage(page + 1);
            header = headerText;
            rowContainer = container;
            rowTemplate = template;
            backButton = back;
            rowTemplate.gameObject.SetActive(false);
            SetScreenId(Id);
            SetDefaultSelection(back != null ? back.gameObject : null);
        }

        public void Render(IReadOnlyList<TrackCardModel> tracks)
        {
            this.tracks = tracks;
            ShowPage(0);
        }

        void ShowPage(int requested)
        {
            if (tracks == null) return;
            int pages = Mathf.Max(1, (tracks.Count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(requested, 0, pages - 1);
            if (counter != null) counter.text = $"{page + 1:00}   /   {pages:00}";
            if (previous != null) previous.interactable = page > 0;
            if (next != null) next.interactable = page + 1 < pages;
            int count = Mathf.Min(PageSize, tracks.Count - page * PageSize);
            EnsureRowCount(count);
            for (int i = 0; i < count; i++)
            {
                TrackCardModel model = tracks[i + page * PageSize];
                ThemedButton row = rows[i];
                row.gameObject.SetActive(true);
                var map = row.GetComponentInChildren<CircuitTrace>(true);
                if (map != null) map.SetLoop(model.outline);
                string length = model.lengthKm > 0f ? $"{model.lengthKm:0.000} km    " : "";
                row.SetText($"<size=66%><color=#63DFEA>{model.location?.ToUpperInvariant()}</color></size>\n" +
                    $"<b>{model.trackName}</b>\n<size=70%><color=#B6C5D8>{length}{model.laps} laps    {model.weatherHint}</color></size>");
            }
            for (int i = count; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(false);
            }

            if (rows.Count > 0 && rows[0].gameObject.activeSelf)
            {
                SetDefaultSelection(rows[0].gameObject);
            }
        }

        void EnsureRowCount(int count)
        {
            while (rows.Count < count)
            {
                int index = rows.Count;
                ThemedButton row = Instantiate(rowTemplate, rowContainer);
                float x = (index % 2) * .5f;
                float y = 1f - (index / 2) / 3f;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = new Vector2(x, y - 1f / 3f);
                rect.anchorMax = new Vector2(x + .5f, y);
                rect.offsetMin = new Vector2(6, 6);
                rect.offsetMax = new Vector2(-6, -6);
                row.Clicked += () => RowActivated?.Invoke(page * PageSize + index);
                rows.Add(row);
            }
        }
    }
}
