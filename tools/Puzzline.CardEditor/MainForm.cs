using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Puzzline.CardEditor;

public sealed class MainForm : Form
{
    private static readonly string[] DeckNames =
    {
        "All", "Basic", "Chaos", "ChaosB", "Custom", "CustomOriginal", "Deleted",
        "Expert", "ExpertB", "Explorer", "Highlander", "Special", "Standard",
        "TagMatch", "TagMatchB", "Unstable", "Tutorial",
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly ListBox cardList = new();
    private readonly CheckBox enabledBox = new() { Text = "启用此卡" };
    private readonly TextBox keyBox = new();
    private readonly TextBox nameZhBox = new();
    private readonly TextBox nameEnBox = new();
    private readonly TextBox descriptionZhBox = new() { Multiline = true, Height = 60, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox descriptionEnBox = new() { Multiline = true, Height = 60, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox templateBox = new();
    private readonly CheckBox[] leftTabs = CreateTabBoxes();
    private readonly CheckBox[] rightTabs = CreateTabBoxes();
    private readonly CheckedListBox deckList = new() { CheckOnClick = true, Height = 100 };
    private readonly TextBox effectFilterBox = new();
    private readonly ListBox availableEffects = new();
    private readonly ListBox selectedEffects = new();
    private readonly TextBox effectDetails = new() { Multiline = true, ReadOnly = true, Height = 78, ScrollBars = ScrollBars.Vertical };
    private readonly Label idPreview = new() { AutoSize = true };
    private readonly Label catalogSummary = new() { AutoSize = true };
    private readonly ToolStripStatusLabel statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label fileLabel = new() { AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

    private ModConfig document = new();
    private EffectCatalog catalog = new();
    private CardDefinition? selectedCard;
    private string configPath;
    private bool loadingControls;

    public MainForm(string? requestedConfigPath)
    {
        configPath = requestedConfigPath ?? FindDefaultConfigPath();
        Text = "Puzzline 卡牌编辑器";
        Width = 1380;
        Height = 900;
        MinimumSize = new Size(1080, 720);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9F);

        BuildLayout();
        WireEvents();
        LoadCatalog();
        LoadDocument(configPath);
    }

    private void BuildLayout()
    {
        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            ColumnCount = 5,
            Padding = new Padding(8, 6, 8, 4),
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < 4; index++) topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topBar.Controls.Add(fileLabel, 0, 0);
        topBar.Controls.Add(MakeButton("打开…", (_, _) => OpenDocument()), 1, 0);
        topBar.Controls.Add(MakeButton("保存", (_, _) => SaveDocument(false)), 2, 0);
        topBar.Controls.Add(MakeButton("另存为…", (_, _) => SaveDocument(true)), 3, 0);
        topBar.Controls.Add(MakeButton("打开配置目录", (_, _) => OpenConfigFolder()), 4, 0);
        Controls.Add(topBar);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 310 };
        Controls.Add(split);
        split.BringToFront();

        var leftPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Padding = new Padding(8) };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.Controls.Add(new Label { Text = "卡牌", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
        cardList.Dock = DockStyle.Fill;
        leftPanel.Controls.Add(cardList, 0, 1);
        var cardButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        cardButtons.Controls.Add(MakeButton("新增", (_, _) => AddCard()));
        cardButtons.Controls.Add(MakeButton("复制", (_, _) => DuplicateCard()));
        cardButtons.Controls.Add(MakeButton("删除", (_, _) => DeleteCard()));
        leftPanel.Controls.Add(cardButtons, 0, 2);
        split.Panel1.Controls.Add(leftPanel);

        var editor = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(12),
            ColumnCount = 2,
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.Panel2.Controls.Add(editor);

        var row = 0;
        AddRow(editor, ref row, "状态", enabledBox);
        AddRow(editor, ref row, "唯一键", keyBox);
        AddRow(editor, ref row, "生成的卡牌 ID", idPreview);
        AddRow(editor, ref row, "中文名称", nameZhBox);
        AddRow(editor, ref row, "英文名称", nameEnBox);
        AddRow(editor, ref row, "中文描述", descriptionZhBox);
        AddRow(editor, ref row, "英文描述", descriptionEnBox);
        AddRow(editor, ref row, "左侧孔位", CreateTabsPanel(leftTabs));
        AddRow(editor, ref row, "右侧孔位", CreateTabsPanel(rightTabs));
        AddRow(editor, ref row, "插画模板卡 ID", templateBox);
        AddRow(editor, ref row, "加入牌组", deckList);
        foreach (var deck in DeckNames) deckList.Items.Add(deck);

        var effectsPanel = BuildEffectsPanel();
        AddRow(editor, ref row, "组合效果", effectsPanel);
        AddRow(editor, ref row, "效果信息", effectDetails);
        AddRow(editor, ref row, "效果目录", catalogSummary);

        var note = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            ForeColor = Color.DarkGoldenrod,
            Text = "提示：原版效果会保留自己的触发时机。部分效果依赖原卡名称、引用卡或场地状态；编辑器会显示警告，但不会禁止实验。保存后必须完全重启游戏。",
        };
        AddRow(editor, ref row, "注意", note);

        var status = new StatusStrip();
        status.Items.Add(statusLabel);
        Controls.Add(status);
    }

    private Control BuildEffectsPanel()
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Top, Height = 310, ColumnCount = 3, RowCount = 3 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        effectFilterBox.PlaceholderText = "搜索效果 ID…";
        effectFilterBox.Dock = DockStyle.Fill;
        table.Controls.Add(effectFilterBox, 0, 0);
        table.SetColumnSpan(effectFilterBox, 1);
        table.Controls.Add(new Label { Text = "已选效果（从上到下）", AutoSize = true }, 2, 0);

        availableEffects.Dock = DockStyle.Fill;
        selectedEffects.Dock = DockStyle.Fill;
        table.Controls.Add(availableEffects, 0, 1);
        table.Controls.Add(selectedEffects, 2, 1);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false };
        buttons.Controls.Add(MakeButton("添加 →", (_, _) => AddEffect()));
        buttons.Controls.Add(MakeButton("← 移除", (_, _) => RemoveEffect()));
        buttons.Controls.Add(MakeButton("上移", (_, _) => MoveEffect(-1)));
        buttons.Controls.Add(MakeButton("下移", (_, _) => MoveEffect(1)));
        table.Controls.Add(buttons, 1, 1);
        return table;
    }

    private void WireEvents()
    {
        cardList.SelectedIndexChanged += (_, _) => SelectCard(cardList.SelectedItem as CardDefinition);
        keyBox.TextChanged += (_, _) => { UpdateIdPreview(); RefreshCardLabel(); };
        nameZhBox.TextChanged += (_, _) => RefreshCardLabel();
        effectFilterBox.TextChanged += (_, _) => RefreshAvailableEffects();
        availableEffects.SelectedIndexChanged += (_, _) => ShowEffectDetails(availableEffects.SelectedItem as EffectInfo);
        availableEffects.DoubleClick += (_, _) => AddEffect();
        selectedEffects.SelectedIndexChanged += (_, _) =>
            ShowEffectDetails(catalog.Effects.FirstOrDefault(effect => effect.Id == selectedEffects.SelectedItem as string));
        foreach (var tab in leftTabs.Concat(rightTabs))
        {
            tab.CheckedChanged += (_, _) => { UpdateTabLabel(tab); UpdateIdPreview(); };
        }
        FormClosing += (_, args) =>
        {
            if (!ValidateAndStoreCurrent(out var error))
            {
                var result = MessageBox.Show($"当前卡牌存在问题：\n{error}\n\n仍然退出吗？", "Puzzline 卡牌编辑器",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                args.Cancel = result != DialogResult.Yes;
            }
        };
    }

    private void LoadCatalog()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "effect-catalog.json");
            catalog = JsonSerializer.Deserialize<EffectCatalog>(File.ReadAllText(path), JsonOptions) ?? new EffectCatalog();
            catalog.Effects = catalog.Effects.OrderBy(effect => effect.Id, StringComparer.OrdinalIgnoreCase).ToList();
            catalogSummary.Text = $"普通效果 {catalog.OrdinaryCardEffectCount}；本编辑器可选 {catalog.SelectableEffectCount}；" +
                                  $"触发时机 {catalog.TimingCount}；另有教程效果 {catalog.TutorialEffectCount}、全局效果 {catalog.GlobalEffectCount}";
            RefreshAvailableEffects();
        }
        catch (Exception exception)
        {
            MessageBox.Show($"无法加载效果目录：\n{exception.Message}", "Puzzline 卡牌编辑器",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadDocument(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                document = new ModConfig { Cards = new List<CardDefinition> { CreateNewCard() } };
            }
            else
            {
                document = JsonSerializer.Deserialize<ModConfig>(File.ReadAllText(path), JsonOptions) ?? new ModConfig();
            }

            document.Cards ??= new List<CardDefinition>();
            configPath = path;
            fileLabel.Text = configPath;
            RefreshCardList();
            if (cardList.Items.Count > 0) cardList.SelectedIndex = 0;
            statusLabel.Text = $"已加载 {document.Cards.Count} 张卡牌";
        }
        catch (Exception exception)
        {
            MessageBox.Show($"无法读取配置：\n{exception.Message}", "Puzzline 卡牌编辑器",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SelectCard(CardDefinition? card)
    {
        if (loadingControls || ReferenceEquals(card, selectedCard)) return;
        if (selectedCard != null && !ValidateAndStoreCurrent(out var error))
        {
            statusLabel.Text = "当前卡牌尚未通过校验：" + error;
        }

        selectedCard = card;
        LoadCardIntoControls(card);
    }

    private void LoadCardIntoControls(CardDefinition? card)
    {
        loadingControls = true;
        var enabled = card != null;
        foreach (Control control in new Control[] { enabledBox, keyBox, nameZhBox, nameEnBox, descriptionZhBox,
                     descriptionEnBox, templateBox, deckList, effectFilterBox, availableEffects, selectedEffects })
            control.Enabled = enabled;

        if (card != null)
        {
            enabledBox.Checked = card.Enabled;
            keyBox.Text = card.Key;
            nameZhBox.Text = card.NameZh;
            nameEnBox.Text = card.NameEn;
            descriptionZhBox.Text = card.DescriptionZh;
            descriptionEnBox.Text = card.DescriptionEn;
            templateBox.Text = card.TemplateCardId ?? "";
            SetTabs(leftTabs, card.LeftTabs);
            SetTabs(rightTabs, card.RightTabs);
            for (var index = 0; index < deckList.Items.Count; index++)
                deckList.SetItemChecked(index, card.Decks.Contains(deckList.Items[index]!.ToString()!, StringComparer.OrdinalIgnoreCase));
            selectedEffects.Items.Clear();
            foreach (var effect in card.Effects) selectedEffects.Items.Add(effect);
        }
        else
        {
            keyBox.Clear(); nameZhBox.Clear(); nameEnBox.Clear(); descriptionZhBox.Clear();
            descriptionEnBox.Clear(); templateBox.Clear(); selectedEffects.Items.Clear();
        }

        loadingControls = false;
        UpdateIdPreview();
    }

    private bool ValidateAndStoreCurrent(out string error)
    {
        error = "";
        if (selectedCard == null) return true;

        var key = keyBox.Text.Trim();
        var decks = deckList.CheckedItems.Cast<object>().Select(item => item.ToString()!).ToList();
        selectedCard.Enabled = enabledBox.Checked;
        selectedCard.Key = key;
        selectedCard.NameZh = nameZhBox.Text.Trim();
        selectedCard.NameEn = nameEnBox.Text.Trim();
        selectedCard.DescriptionZh = descriptionZhBox.Text.Trim();
        selectedCard.DescriptionEn = descriptionEnBox.Text.Trim();
        selectedCard.TemplateCardId = string.IsNullOrWhiteSpace(templateBox.Text) ? null : templateBox.Text.Trim();
        selectedCard.LeftTabs = leftTabs.Select(tab => tab.Checked).ToList();
        selectedCard.RightTabs = rightTabs.Select(tab => tab.Checked).ToList();
        selectedCard.Effects = selectedEffects.Items.Cast<object>().Select(item => item.ToString()!).ToList();
        selectedCard.Decks = decks;
        return ValidateCard(selectedCard, out error);
    }

    private bool ValidateCard(CardDefinition card, out string error)
    {
        if (!Regex.IsMatch(card.Key, "^[A-Za-z0-9]+$"))
        {
            error = $"卡牌“{card.NameZh}”的唯一键只能包含英文字母和数字。";
            return false;
        }
        if (document.Cards.Any(other => !ReferenceEquals(other, card) &&
                                        string.Equals(other.Key, card.Key, StringComparison.Ordinal)))
        {
            error = $"卡牌“{card.NameZh}”的唯一键与另一张卡重复。";
            return false;
        }
        if (card.Effects.Count == 0)
        {
            error = $"卡牌“{card.NameZh}”至少需要一个效果。";
            return false;
        }
        var knownEffects = catalog.Effects.Select(effect => effect.Id).ToHashSet(StringComparer.Ordinal);
        var unknownEffects = card.Effects.Where(effect => !knownEffects.Contains(effect)).ToArray();
        if (unknownEffects.Length > 0)
        {
            error = $"卡牌“{card.NameZh}”包含未知效果：{string.Join(", ", unknownEffects)}。";
            return false;
        }
        if (card.Decks.Count == 0)
        {
            error = $"卡牌“{card.NameZh}”至少需要一个牌组。";
            return false;
        }

        error = "";
        return true;
    }

    private bool ValidateDocument(out string error)
    {
        foreach (var card in document.Cards)
        {
            if (!ValidateCard(card, out error)) return false;
        }
        error = "";
        return true;
    }

    private void SaveDocument(bool saveAs)
    {
        if (!ValidateAndStoreCurrent(out var error))
        {
            MessageBox.Show(error, "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!ValidateDocument(out error))
        {
            MessageBox.Show(error, "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (saveAs)
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
                FileName = Path.GetFileName(configPath),
                InitialDirectory = Path.GetDirectoryName(configPath),
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            configPath = dialog.FileName;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
            File.WriteAllText(configPath, JsonSerializer.Serialize(document, JsonOptions));
            fileLabel.Text = configPath;
            statusLabel.Text = $"已保存 {document.Cards.Count} 张卡牌；请完全重启 Puzzline";
            MessageBox.Show("保存成功。请完全退出并重新启动 Puzzline 以加载新配置。", "Puzzline 卡牌编辑器",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show($"保存失败：\n{exception.Message}", "Puzzline 卡牌编辑器",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenDocument()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = Path.GetDirectoryName(configPath),
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) LoadDocument(dialog.FileName);
    }

    private void OpenConfigFolder()
    {
        var directory = Path.GetDirectoryName(configPath);
        if (directory != null) Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true });
    }

    private void AddCard()
    {
        ValidateAndStoreCurrent(out _);
        var card = CreateNewCard();
        var suffix = 1;
        while (document.Cards.Any(item => item.Key == card.Key)) card.Key = "NewCard" + suffix++;
        document.Cards.Add(card);
        RefreshCardList();
        cardList.SelectedItem = card;
    }

    private void DuplicateCard()
    {
        if (selectedCard == null) return;
        ValidateAndStoreCurrent(out _);
        var json = JsonSerializer.Serialize(selectedCard, JsonOptions);
        var copy = JsonSerializer.Deserialize<CardDefinition>(json, JsonOptions)!;
        var suffix = 2;
        var baseKey = selectedCard.Key;
        do copy.Key = baseKey + suffix++; while (document.Cards.Any(item => item.Key == copy.Key));
        copy.NameZh += " 副本";
        copy.NameEn += " Copy";
        document.Cards.Add(copy);
        RefreshCardList();
        cardList.SelectedItem = copy;
    }

    private void DeleteCard()
    {
        if (selectedCard == null) return;
        if (MessageBox.Show($"删除“{selectedCard.NameZh}”？尚未保存前仍可通过重新打开配置恢复。", "删除卡牌",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var index = document.Cards.IndexOf(selectedCard);
        document.Cards.Remove(selectedCard);
        selectedCard = null;
        RefreshCardList();
        if (cardList.Items.Count > 0) cardList.SelectedIndex = Math.Min(index, cardList.Items.Count - 1);
        else LoadCardIntoControls(null);
    }

    private void AddEffect()
    {
        if (availableEffects.SelectedItem is EffectInfo effect)
        {
            selectedEffects.Items.Add(effect.Id);
            selectedEffects.SelectedIndex = selectedEffects.Items.Count - 1;
        }
    }

    private void RemoveEffect()
    {
        var index = selectedEffects.SelectedIndex;
        if (index < 0) return;
        selectedEffects.Items.RemoveAt(index);
        if (selectedEffects.Items.Count > 0) selectedEffects.SelectedIndex = Math.Min(index, selectedEffects.Items.Count - 1);
    }

    private void MoveEffect(int delta)
    {
        var index = selectedEffects.SelectedIndex;
        var target = index + delta;
        if (index < 0 || target < 0 || target >= selectedEffects.Items.Count) return;
        var item = selectedEffects.Items[index];
        selectedEffects.Items.RemoveAt(index);
        selectedEffects.Items.Insert(target, item);
        selectedEffects.SelectedIndex = target;
    }

    private void ShowEffectDetails(EffectInfo? effect)
    {
        if (effect == null) { effectDetails.Clear(); return; }
        var warning = effect.Warnings.Count == 0 ? "无静态警告" : string.Join("；", effect.Warnings);
        effectDetails.Text = $"ID: {effect.Id}\r\n触发时机: {string.Join(", ", effect.Timings)}\r\n" +
                             $"机制类型: {string.Join(", ", effect.OperationKinds)}\r\n提示: {warning}";
    }

    private void RefreshAvailableEffects()
    {
        var filter = effectFilterBox.Text.Trim();
        var items = catalog.Effects.Where(effect => filter.Length == 0 ||
            effect.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
        availableEffects.BeginUpdate();
        availableEffects.Items.Clear();
        availableEffects.Items.AddRange(items);
        availableEffects.EndUpdate();
    }

    private void RefreshCardList()
    {
        var previouslySelected = selectedCard;
        loadingControls = true;
        cardList.Items.Clear();
        cardList.Items.AddRange(document.Cards.Cast<object>().ToArray());
        loadingControls = false;
        if (previouslySelected != null && document.Cards.Contains(previouslySelected)) cardList.SelectedItem = previouslySelected;
    }

    private void RefreshCardLabel()
    {
        if (loadingControls || selectedCard == null) return;
        selectedCard.Key = keyBox.Text;
        selectedCard.NameZh = nameZhBox.Text;
        var index = cardList.SelectedIndex;
        cardList.Refresh();
        if (index >= 0) cardList.SelectedIndex = index;
    }

    private void UpdateIdPreview()
    {
        idPreview.Text = $"{keyBox.Text.Trim()}_{TabsToShape(leftTabs)}_{TabsToShape(rightTabs)}";
    }

    private static string TabsToShape(IEnumerable<CheckBox> boxes) => new(boxes.Select(box => box.Checked ? 'O' : 'X').ToArray());

    private static void SetTabs(IReadOnlyList<CheckBox> boxes, IReadOnlyList<bool>? values)
    {
        for (var index = 0; index < boxes.Count; index++) boxes[index].Checked = values != null && index < values.Count && values[index];
    }

    private static void UpdateTabLabel(CheckBox box) => box.Text = box.Checked ? "O" : "X";

    private static CheckBox[] CreateTabBoxes() => Enumerable.Range(0, 3).Select(_ => new CheckBox
    {
        Appearance = Appearance.Button,
        AutoSize = false,
        Width = 52,
        Height = 34,
        Text = "X",
        TextAlign = ContentAlignment.MiddleCenter,
    }).ToArray();

    private static Control CreateTabsPanel(IEnumerable<CheckBox> boxes)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        foreach (var box in boxes) panel.Controls.Add(box);
        return panel;
    }

    private static Button MakeButton(string text, EventHandler handler)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += handler;
        return button;
    }

    private static void AddRow(TableLayoutPanel table, ref int row, string label, Control control)
    {
        table.RowCount = row + 1;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 8, 3) }, 0, row);
        control.Dock = control is Label ? DockStyle.None : DockStyle.Top;
        control.Margin = new Padding(3, 4, 3, 6);
        table.Controls.Add(control, 1, row);
        row++;
    }

    private static CardDefinition CreateNewCard() => new()
    {
        Effects = new List<string> { "CodexDraw2Self" },
        Decks = new List<string> { "All", "CustomOriginal" },
    };

    private static string FindDefaultConfigPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 8 && directory != null; depth++, directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "Puzzline", "BepInEx", "config", "puzzline-more-cards.json");
            if (File.Exists(candidate) || Directory.Exists(Path.GetDirectoryName(candidate))) return candidate;
        }
        return Path.Combine(AppContext.BaseDirectory, "puzzline-more-cards.json");
    }
}
