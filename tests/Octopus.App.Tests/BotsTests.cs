using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Octopus.App.Bots;
using Octopus.App.Common;
using Octopus.App.Composition;
using Octopus.App.Services;
using Octopus.App.Shell;
using Octopus.App.Sidebar;
using Octopus.Core.Agents;
using Octopus.Core.Bots;
using Octopus.Platform;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;
using Xunit;

namespace Octopus.App.Tests;

public sealed class BotsTests
{
    [Fact]
    public void ConnectorTokenUrlsAreHttpsAndOnlyOnTokenConnectors()
    {
        var withUrl = BotCatalog.ConnectorApps.Where(a => a.TokenUrl is not null).ToList();
        Assert.NotEmpty(withUrl);
        foreach (var app in withUrl)
        {
            Assert.True(Uri.TryCreate(app.TokenUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps, app.Id);
            Assert.Contains(app.AuthMode, new[] { "bearer", "apikey" });
        }

        Assert.Equal("https://github.com/settings/personal-access-tokens/new", BotCatalog.FindConnectorApp("github")!.TokenUrl);
        Assert.Null(BotCatalog.FindConnectorApp("context7")!.TokenUrl);
    }

    [Fact]
    public void AimlApiConnector_IsRemoteOAuthMcpOnExactHost_AndReusedAsMcpTemplate()
    {
        var app = BotCatalog.FindConnectorApp("aimlapi");
        Assert.NotNull(app);
        Assert.Equal("AI/ML API", app!.Name);
        Assert.Equal("coding", app.CategoryId);
        Assert.Equal("http", app.Transport);
        Assert.Equal("oauth", app.AuthMode);
        Assert.Null(app.TokenUrl);
        Assert.Null(app.UrlVariable);
        Assert.Contains("pay-as-you-go", app.DescriptionEn);

        var resolved = BotCatalog.ResolveMcpUrl(app);
        Assert.Equal("https://mcp.aimlapi.com/mcp", resolved);
        var uri = new Uri(resolved!);
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.Equal("mcp.aimlapi.com", uri.Host);

        var template = Assert.Single(Octopus.Core.Mcp.McpTemplateCatalog.AllWithBotConnectors(), t => t.Id == "connector:aimlapi");
        Assert.Equal("https://mcp.aimlapi.com/mcp", template.Url);
        Assert.Equal(Octopus.Core.Mcp.McpTransportKinds.Http, template.Transport);
        Assert.True(ConnectorIconStore.Instance.Contains("aimlapi"));
    }

    [Theory]
    [InlineData("github", "https://api.githubcopilot.com/mcp/", "bearer", false, true)]
    [InlineData("github", "https://api.githubcopilot.com/mcp/", "bearer", true, false)]
    [InlineData("amap", null, "apikey", false, true)]
    [InlineData("amap", "https://mcp.amap.com/mcp?key=k", "apikey", false, false)]
    [InlineData("linear", "https://mcp.linear.app/mcp", "oauth", false, false)]
    [InlineData("context7", "https://mcp.context7.com/mcp", "none", false, false)]
    public void ConnectorItem_ShowsGetTokenShortcutOnlyWhileCredentialIsMissing(
        string appId, string? url, string authMode, bool hasSecret, bool expectQuickBar)
    {
        string? opened = null;
        var item = new BotConnectorItemViewModel(
            "bot",
            new BotConnectorBinding { AppId = appId, Url = url, AuthMode = authMode, HasSecret = hasSecret },
            bots: null!,
            setEnabled: (_, _) => { },
            remove: _ => { },
            openUrl: u => opened = u);

        Assert.Equal(expectQuickBar, item.ShowQuickTokenBar);

        if (BotCatalog.FindConnectorApp(appId)!.TokenUrl is { } tokenUrl)
        {
            Assert.True(item.HasTokenUrl);
            item.OpenTokenPageCommand.Execute(null);
            Assert.Equal(tokenUrl, opened);
        }
        else
        {
            Assert.False(item.HasTokenUrl);
            item.OpenTokenPageCommand.Execute(null);
            Assert.Null(opened);
        }
    }

    [Fact]
    public void CatalogRow_ExposesGetTokenShortcutOnlyForAppsWithTokenPage()
    {
        string? opened = null;
        var github = new ConnectorAppRowViewModel(BotCatalog.FindConnectorApp("github")!, false, _ => { }, u => opened = u);
        var context7 = new ConnectorAppRowViewModel(BotCatalog.FindConnectorApp("context7")!, false, _ => { }, u => opened = u);

        Assert.True(github.HasTokenUrl);
        Assert.False(context7.HasTokenUrl);

        context7.OpenTokenPageCommand.Execute(null);
        Assert.Null(opened);
        github.OpenTokenPageCommand.Execute(null);
        Assert.Equal("https://github.com/settings/personal-access-tokens/new", opened);
    }

    [AvaloniaFact]
    public void CreateBot_CreatesHomeDirectoryWithOwnershipSplit()
    {
        var bots = AppHost.Get<IBotService>();
        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "pr", "盯住 PR 与 CI"));

        var homePath = bots.GetHomePath(bot);
        Assert.True(Directory.Exists(homePath));
        Assert.True(Directory.Exists(Path.Combine(homePath, "memory")));
        Assert.True(Directory.Exists(Path.Combine(homePath, "skills")));
        Assert.True(File.Exists(bots.Home.GetSoulPath(bot)));
        Assert.True(File.Exists(bots.Home.GetMemoryPath(bot)));
        Assert.True(File.Exists(bots.Home.GetAgentsPath(bot)));
        Assert.True(File.Exists(bots.Home.GetClaudePath(bot)));
        Assert.True(File.Exists(bots.Home.GetManifestPath(bot)));
        Assert.Equal("@AGENTS.md", File.ReadAllText(bots.Home.GetClaudePath(bot)).Trim());

        // User edits to SOUL.md and MEMORY.md must survive managed mirror syncs.
        File.WriteAllText(bots.Home.GetSoulPath(bot), "# Custom Soul\nKeep everything concise.");
        File.WriteAllText(bots.Home.GetMemoryPath(bot), "# Memory\n- Prefers short PR summaries");

        bots.AddConnector(bot.Id, "github");

        Assert.Contains("Custom Soul", File.ReadAllText(bots.Home.GetSoulPath(bot)));
        Assert.Contains("Prefers short PR summaries", File.ReadAllText(bots.Home.GetMemoryPath(bot)));
        Assert.Contains("GitHub", File.ReadAllText(bots.Home.GetAgentsPath(bot)));
        Assert.Contains("GitHub", File.ReadAllText(bots.Home.GetManifestPath(bot)));
    }

    [AvaloniaFact]
    public void RailEntry_SwitchesBetweenBotModeAndProjectMode()
    {
        var projects = AppHost.Get<IProjectService>();
        var bots = AppHost.Get<IBotService>();
        var shell = AppHost.Get<ShellViewModel>();

        var tempDir = Directory.CreateTempSubdirectory("octopus-bot-proj-").FullName;
        try
        {
            var project = projects.AddProject(tempDir, "Demo");
            Assert.False(shell.IsBotMode);
            Assert.False(shell.Rail.IsBotMode);

            shell.Rail.EnterBotModeCommand.Execute(null);
            Assert.True(bots.IsBotMode);
            Assert.True(shell.IsBotMode);
            Assert.True(shell.Rail.IsBotMode);
            Assert.All(shell.Rail.Chips, c => Assert.False(c.IsCurrent));

            // Selecting a project on the rail returns to project mode.
            shell.Rail.Chips.Single(c => c.Id == project.Id).SelectCommand.Execute(null);
            Assert.False(bots.IsBotMode);
            Assert.False(shell.IsBotMode);
            Assert.True(shell.Rail.Chips.Single(c => c.Id == project.Id).IsCurrent);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch (IOException) { }
        }
    }

    [AvaloniaFact]
    public async Task BotPanel_SchemeATree_CreatesBotExpandsChatsAndFilters()
    {
        var bots = AppHost.Get<IBotService>();
        var dialogs = AppHost.Get<FakeDialogService>();
        var panel = AppHost.Get<BotPanelViewModel>();

        Assert.True(panel.IsEmpty);
        Assert.NotEmpty(panel.StarterTemplates);

        dialogs.NextBotRequest = new NewBotRequest("PR 审查员", "claude", "#3b82d6", "pr", "自动审查 PR");
        await panel.NewBotCommand.ExecuteAsync(null);

        Assert.False(panel.IsEmpty);
        Assert.Equal(1, panel.BotCount);
        Assert.Single(panel.BotNodes);
        var node = panel.BotNodes[0];
        Assert.Equal("PR 审查员", node.Name);
        Assert.True(node.IsExpanded);
        Assert.Single(node.Chats);
        Assert.True(node.Chats[0].IsHome);

        // Add a second chat from the tree node.
        node.NewChatCommand.Execute(null);
        Assert.Equal(2, panel.BotNodes[0].Chats.Count);

        // Toggle collapse on active bot.
        panel.BotNodes[0].ToggleCommand.Execute(null);
        Assert.False(panel.BotNodes[0].IsExpanded);

        // Search expands matching bots and filters chats.
        panel.SearchQuery = "Home";
        Assert.Single(panel.BotNodes);
        Assert.True(panel.BotNodes[0].IsExpanded);
        Assert.Single(panel.BotNodes[0].Chats);
    }

    [AvaloniaFact]
    public void BotPanel_NestsDelegatedChatsUnderTheChatThatStartedThem()
    {
        var bots = AppHost.Get<IBotService>();
        var panel = AppHost.Get<BotPanelViewModel>();
        var caller = bots.CreateBot(new NewBotRequest("Dispatcher", "claude", "#000000", null, null));
        var worker = bots.CreateBot(new NewBotRequest("Worker", "claude", "#000000", null, null));
        var active = bots.CurrentBot?.Id;
        var root = bots.CreateChat(caller.Id, title: "release plan", activate: false)!;
        var delegated = bots.CreateDelegatedChat(worker.Id, "release notes", root.Id, null, null)!;

        Assert.Equal(active, bots.CurrentBot?.Id);
        panel.Rebuild();

        var callerNode = panel.BotNodes.Single(n => n.BotId == caller.Id);
        Assert.Equal(0, callerNode.Chats.Single(c => c.ChatId == root.Id).Depth);
        var nested = callerNode.Chats.Single(c => c.ChatId == delegated.Id);
        Assert.Equal(1, nested.Depth);
        Assert.True(nested.IsDelegated);
        Assert.True(nested.IndentMargin.Left > 0);
        Assert.Equal("Worker", nested.RunsInBotName);
        // The default UI language is Chinese, so assert on the Bot name rather than the localized prefix.
        Assert.Contains("Worker", nested.Subtitle, StringComparison.Ordinal);

        // The delegated chat is shown once, under its caller, not again at the executing Bot's root.
        Assert.DoesNotContain(panel.BotNodes.Single(n => n.BotId == worker.Id).Chats, c => c.ChatId == delegated.Id);

        // Search flattens the tree so a matching row is never buried behind a collapsed parent.
        panel.SearchQuery = "release notes";
        Assert.Contains(panel.BotNodes.SelectMany(n => n.Chats), c => c.ChatId == delegated.Id && c.Depth == 0);
    }


    [AvaloniaFact]
    public void BotRightPanel_AndConnectorCatalog_WorkAcrossAllFourTabs()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();

        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "blank", "负责代码巡检"));
        File.WriteAllText(bots.Home.GetMemoryPath(bot), "# Memory\n- Rule: Never merge without approval");
        bots.AddWorkItem(bot.Id, "PR #131 CI green", BotWorkItemStatus.NeedsYou, "Merge now?", ["Merge", "Hold"], bot.HomeChatId);

        right.Refresh();
        Assert.True(Frames.Until(() => right.HasMemory, milliseconds: 2000));

        // Tab 1: Home
        Assert.True(right.IsHomeTab);
        Assert.Equal("西瓜", right.BotName);
        Assert.Equal("bot", right.BotSlug);
        Assert.True(right.HasWorkItems);
        Assert.True(right.HasMemory);
        Assert.Equal(1, right.NeedsCount);

        // Tab 2: Connectors + Catalog modal VM
        right.TabKey = "connectors";
        Assert.True(right.IsConnectorsTab);
        Assert.True(right.HasNoConnectors);
        Assert.Contains("西瓜", right.ConnectorsEmptyDescription);

        var catalog = new ConnectorCatalogViewModel(bot, bots);
        Assert.NotEmpty(catalog.Categories);
        Assert.NotEmpty(catalog.Groups);

        // Filter by coding category (9 global + 3 domestic apps: Gitee, Yunxiao, JihuLab)
        var coding = catalog.Categories.Single(c => c.Id == "coding");
        Assert.Equal(12, coding.Count);
        coding.SelectCommand.Execute(null);
        Assert.Single(catalog.Groups);
        Assert.Equal(12, catalog.Groups[0].Apps.Count);

        // Add GitHub from catalog and add custom URL connector
        catalog.Groups[0].Apps.Single(a => a.AppId == "github").ToggleCommand.Execute(null);
        catalog.CustomUrlName = "Local MCP";
        catalog.CustomUrl = "https://mcp.example.com/sse";
        catalog.AddByUrlCommand.Execute(null);

        Assert.True(right.HasConnectors);
        Assert.Equal(2, right.Connectors.Count);

        // Search domestic apps by Chinese name (Feishu, AMap, Tencent Docs)
        catalog.Categories.Single(c => c.Id == "all").SelectCommand.Execute(null);
        catalog.SearchQuery = "飞书";
        Assert.Contains(catalog.Groups.SelectMany(g => g.Apps), a => a.AppId == "feishu");
        catalog.SearchQuery = "高德";
        Assert.Contains(catalog.Groups.SelectMany(g => g.Apps), a => a.AppId == "amap");
        catalog.SearchQuery = "";

        // Tab 3: Chats (search + close + reopen)
        right.TabKey = "chats";
        Assert.True(right.IsChatsTab);
        var extraChat = bots.CreateChat(bot.Id, "codex", "Codex Chat")!;
        Assert.Equal(2, right.FilteredChats.Count);
        bots.CloseChat(bot.Id, extraChat.Id);
        Assert.True(right.FilteredChats.Single(c => c.ChatId == extraChat.Id).IsClosed);

        // Tab 4: Files (points at bot's home directory)
        right.TabKey = "files";
        Assert.True(right.IsFilesTab);
        Assert.Equal(bots.GetHomePath(bot), right.Files.Root);
    }

    [AvaloniaFact]
    public void BotMode_WorksIndependentlyWithZeroProjects_AndRendersDialogsCleanly()
    {
        var projects = AppHost.Get<IProjectService>();
        var bots = AppHost.Get<IBotService>();
        var shellVm = AppHost.Get<ShellViewModel>();

        Assert.Empty(projects.Projects);
        bots.SetBotMode(true);
        Assert.True(shellVm.Workspace.IsBotMode);
        Assert.True(shellVm.Workspace.ShowNoBotEmpty);
        Assert.False(shellVm.Workspace.ShowNoProjectEmpty);

        // Render NewBotDialogView inside a window to ensure Arc inputs & selects bind cleanly.
        var catalog = AppHost.Get<Octopus.Agents.IAgentCatalog>();
        var scanner = AppHost.Get<Octopus.Agents.IAgentScanner>();
        var settings = AppHost.Get<Octopus.Storage.ISettingsStore>();
        var newBotVm = new NewBotDialogViewModel(catalog, scanner, settings);
        var dlgWindow = new Window { Width = 520, Height = 560, Content = new NewBotDialogView(newBotVm) };
        dlgWindow.Show();
        try
        {
            Assert.NotEmpty(newBotVm.HostOptions);
            Assert.NotEmpty(newBotVm.AgentOptions);
            Assert.Equal("local", newBotVm.SelectedHostKey);
        }
        finally
        {
            dlgWindow.Close();
        }

        // Creating a bot with 0 projects succeeds and opens its dock layout cleanly.
        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "blank", "独立运行", "local"));
        Assert.Equal("local", bot.HostDeviceKey);
        Assert.Empty(projects.Projects);
        Assert.True(shellVm.Workspace.HasProject);
        Assert.NotNull(shellVm.Workspace.CurrentLayout);
    }

    [AvaloniaFact]
    public void BotHomeSettings_ShareSecurityCheck_AndAvatarPicker_WorkCleanly()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();
        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#93c5fd", "blank", "负责巡检", "local"));

        right.Refresh();
        Assert.True(right.IsHomeOverview);
        Assert.False(right.IsHomeSettings);

        // Enter in-panel settings (< 西瓜 / 设置)
        right.OpenSettingsCommand.Execute(null);
        Assert.True(right.IsHomeSettings);
        Assert.False(right.IsHomeOverview);

        // Toggle settings & verify persistence on BotDefinition
        right.LookAroundEnabled = false;
        right.TidyUpMemoryEnabled = false;
        right.StaleAfterDaysKey = "7";
        right.NotifyTaskCompleted = false;
        right.CyclePermissionModeCommand.Execute(null);
        right.CycleWhoCanAskCommand.Execute(null);

        var updated = bots.Bots.Single(b => b.Id == bot.Id);
        Assert.False(updated.LookAroundEnabled);
        Assert.False(updated.TidyUpMemoryEnabled);
        Assert.Equal(7, updated.StaleAfterDays);
        Assert.False(updated.NotifyTaskCompleted);
        Assert.Equal("ask", updated.PermissionMode);
        Assert.Equal("members", updated.WhoCanAsk);

        // Share dialog: security check clean vs secret detected
        var shareVm = new BotShareDialogViewModel(updated, bots);
        Assert.True(shareVm.SecurityCheckClean);
        File.WriteAllText(bots.Home.GetMemoryPath(updated), "# Memory\n- token sk-secret123456");
        shareVm.IncludeMemory = true;
        Assert.False(shareVm.SecurityCheckClean);
        Assert.Contains("SOUL.md", shareVm.BuildShareBundle());

        var shareWin = new Window { Width = 480, Height = 560, Content = new BotShareDialogView(shareVm) };
        shareWin.Show();
        shareWin.Close();

        // Avatar picker: carousel cycling & rendering
        var avatarVm = new BotAvatarPickerViewModel(updated);
        avatarVm.NextCommand.Execute(null);
        Assert.Equal("Bot", avatarVm.Choice.Icon);
        var avatarWin = new Window { Width = 460, Height = 360, Content = new BotAvatarPickerView(avatarVm) };
        avatarWin.Show();
        avatarWin.Close();

        // Return to Home overview
        right.CloseSettingsCommand.Execute(null);
        Assert.True(right.IsHomeOverview);
    }

    [AvaloniaFact]
    public void ShellView_RendersBotPanelsWithoutErrors()
    {
        var bots = AppHost.Get<IBotService>();
        bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "blank", "日常协助"));

        var shellVm = AppHost.Get<ShellViewModel>();
        shellVm.IsRightPanelOpen = true;
        var window = new Window { Width = 1280, Height = 800, Content = new ShellView { DataContext = shellVm } };
        window.Show();
        try
        {
            Assert.True(shellVm.IsBotMode);
            Assert.True(shellVm.Workspace.HasProject);
            Assert.NotNull(shellVm.Workspace.CurrentLayout);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task BotConnectors_ResolveVendorMcpUrls_SyncMcpJson_AndInjectSecretsIntoAcp()
    {
        var bots = AppHost.Get<IBotService>();
        var secrets = AppHost.Get<ISecretStore>();

        // Verify vendor MCP URL template expansion
        var gitlab = BotCatalog.FindConnectorApp("gitlab")!;
        Assert.Equal("https://gitlab.com/api/v4/mcp", BotCatalog.ResolveMcpUrl(gitlab));
        Assert.Equal("https://git.corp.internal/api/v4/mcp", BotCatalog.ResolveMcpUrl(gitlab, "https://git.corp.internal/"));

        var datadog = BotCatalog.FindConnectorApp("datadog")!;
        Assert.Equal("https://mcp.datadoghq.eu/v1/mcp", BotCatalog.ResolveMcpUrl(datadog, "datadoghq.eu"));

        var bot = bots.CreateBot(new NewBotRequest("MCP Bot", "claude", "#5b5bd6", "blank", "MCP 集成测试"));

        // Add Context7 (no-auth official remote MCP) + custom SSE MCP with Bearer token
        var c7 = bots.AddConnector(bot.Id, "context7")!;
        Assert.Equal("https://mcp.context7.com/mcp", c7.Url);
        Assert.Equal("none", c7.AuthMode);

        var custom = (await bots.AddCustomUrlConnectorAsync(
            bot.Id,
            "Internal MCP",
            "https://mcp.internal.test/sse",
            transport: "sse",
            bearerToken: "secret-pat-999"))!;
        Assert.True(custom.HasSecret);
        Assert.Equal("sse", custom.Transport);

        // .mcp.json is written with both servers, NEVER containing the plaintext secret
        var mcpJsonPath = bots.Home.GetMcpConfigPath(bot);
        Assert.True(File.Exists(mcpJsonPath));
        var mcpJson = File.ReadAllText(mcpJsonPath);
        Assert.Contains("https://mcp.context7.com/mcp", mcpJson);
        Assert.Contains("https://mcp.internal.test/sse", mcpJson);
        Assert.DoesNotContain("secret-pat-999", mcpJson);

        // ACP MCP server list includes Authorization header resolved from ISecretStore
        var acpServers = await bots.BuildAcpMcpServersAsync(bot.Id);
        Assert.Equal(2, acpServers.Count);
        var sseServer = Assert.Single(acpServers, s => s.Transport == "sse");
        Assert.Equal("Bearer secret-pat-999", sseServer.Headers["Authorization"]);

        // Merge with global ACP MCP servers gives precedence to Bot-specific connectors
        var merged = BotConnectorRuntime.MergeMcpServers(
            [
                new AcpMcpServerConfig { Name = "context7", Transport = "http", Url = "https://old.example/mcp" },
                new AcpMcpServerConfig { Name = "global-only", Transport = "http", Url = "https://global.example/mcp" },
            ],
            acpServers);
        Assert.Equal(3, merged.Count);
        Assert.Equal("https://mcp.context7.com/mcp", merged.Single(s => s.Name == "context7").Url);
        Assert.Contains(merged, s => s.Name == "global-only");

        // Removing the custom connector deletes its secret from ISecretStore
        bots.RemoveConnector(bot.Id, custom.Id);
        await Task.Delay(50);
        Assert.Null(await secrets.GetAsync(BotConnectorRuntime.SecretService, BotConnectorRuntime.SecretName(bot.Id, custom.Id)));

        // Disabling remaining connector removes stale .mcp.json
        bots.SetConnectorEnabled(bot.Id, c7.Id, false);
        Assert.False(File.Exists(mcpJsonPath));
    }

    [AvaloniaFact]
    public async Task BotShareLink_RoundTripsAndImportsViaDeepLinkAndPanelCommand()
    {
        var bots = AppHost.Get<IBotService>();
        var dialogs = AppHost.Get<FakeDialogService>();
        var panel = AppHost.Get<BotPanelViewModel>();

        var original = bots.CreateBot(new NewBotRequest("巡检官", "claude", "#3b82d6", "ci", "定时巡检构建与日志"));
        await bots.AddCustomUrlConnectorAsync(original.Id, "Corp MCP", "https://mcp.corp.test/mcp", "http", "super-secret-token");
        bots.UpdateBotSettings(original.Id, b =>
        {
            b.SetupNotes = "请先配置 Corp MCP 的 Bearer Token";
            b.LookAroundIntervalHours = 2;
        });

        var shareVm = new BotShareDialogViewModel(bots.Bots.Single(b => b.Id == original.Id), bots);
        var link = shareVm.BuildShareLink();
        Assert.StartsWith(BotShareCodec.ImportUriPrefix, link, StringComparison.Ordinal);

        // Decode & validate no secrets were included
        Assert.True(BotShareCodec.TryDecodeString(link, out var decoded, out var error));
        Assert.Null(error);
        Assert.NotNull(decoded);
        Assert.Equal("巡检官", decoded.Name);
        Assert.Equal(2, decoded.LookAroundIntervalHours);
        Assert.Single(decoded.Connectors);
        Assert.DoesNotContain("super-secret-token", link);

        // Invalid links are rejected safely
        Assert.False(BotShareCodec.TryDecodeString("octopus://bot/import?data=!!!invalid!!!", out _, out _));
        Assert.False(BotShareCodec.TryDecodeString("https://example.com/bot", out _, out _));

        // Render BotImportDialogView headlessly
        var importVm = new BotImportDialogViewModel(decoded);
        Assert.True(importVm.SecurityCheckClean);
        Assert.True(importVm.HasSetupNotes);
        var win = new Window { Width = 460, Height = 520, Content = new BotImportDialogView(importVm) };
        win.Show();
        win.Close();

        // Import via BotPanelViewModel.ImportBotFromLinkCommand
        dialogs.NameAnswer = link;
        dialogs.ConfirmBotImportAnswer = true;
        await panel.ImportBotFromLinkCommand.ExecuteAsync(null);

        Assert.Equal(2, bots.Bots.Count);
        var imported = bots.CurrentBot!;
        Assert.NotEqual(original.Id, imported.Id);
        Assert.Equal("巡检官", imported.Name);
        Assert.Single(imported.Connectors);
        Assert.False(imported.Connectors[0].HasSecret);
        Assert.Contains("定时巡检构建与日志", File.ReadAllText(bots.Home.GetSoulPath(imported)));
        Assert.True(File.Exists(bots.Home.GetMcpConfigPath(imported)));
    }

    [AvaloniaFact, FreshApp]
    public void BotRailAvatarFrame_ShowsEmptySingleGridAndCapsAtFour()
    {
        var bots = AppHost.Get<IBotService>();
        var rail = AppHost.Get<ProjectRailViewModel>();

        var win = new Window { Width = 120, Height = 500, Content = new ProjectRailView { DataContext = rail } };
        win.Show();
        try
        {
            // 0 bots, inactive: dashed empty avatar frame.
            Assert.True(rail.ShowEmptyBotFrame);
            Assert.True(rail.ShowEmptyBotDashedFrame);
            Assert.False(rail.ShowBotIdleFrame);
            Assert.False(rail.HasAnyBot);
            Assert.False(rail.ShowSingleBotAvatar);
            Assert.False(rail.ShowBotAvatarGrid);
            Assert.Null(rail.SingleBotAvatar);
            Assert.Empty(rail.BotAvatars);

            // Entering Bot mode with 0 bots swaps dashed frame to accent highlight ring.
            rail.EnterBotModeCommand.Execute(null);
            Assert.True(rail.IsBotMode);
            Assert.False(rail.ShowEmptyBotDashedFrame);
            Assert.False(rail.ShowBotIdleFrame);

            // 1 bot: fills the frame with that bot's full avatar.
            var b1 = bots.CreateBot(new NewBotRequest("Alpha", "claude", "#2f9e63", "blank", null));
            Assert.True(rail.HasAnyBot);
            Assert.True(rail.ShowSingleBotAvatar);
            Assert.False(rail.ShowBotAvatarGrid);
            Assert.NotNull(rail.SingleBotAvatar);
            Assert.Equal("A", rail.SingleBotAvatar!.Initial);
            Assert.True(rail.SingleBotAvatar.ShowInitial);
            Assert.Equal(Color.Parse("#2f9e63"), Assert.IsAssignableFrom<ISolidColorBrush>(rail.SingleBotAvatar.Background).Color);

            // Updating appearance refreshes the rail avatar immediately.
            bots.SetBotAppearance(b1.Id, "#3b82d6", "Cat", null);
            Assert.NotNull(rail.SingleBotAvatar);
            Assert.True(rail.SingleBotAvatar!.HasIcon);
            Assert.Equal(LucideIconKind.Cat, rail.SingleBotAvatar.EffectiveIconKind);
            Assert.Equal(Color.Parse("#3b82d6"), Assert.IsAssignableFrom<ISolidColorBrush>(rail.SingleBotAvatar.Background).Color);

            // Leaving Bot mode shows the idle avatar frame border.
            bots.SetBotMode(false);
            Assert.True(rail.ShowBotIdleFrame);
            Assert.False(rail.ShowEmptyBotDashedFrame);

            // 2..4 bots: switches to 2x2 grid.
            var b2 = bots.CreateBot(new NewBotRequest("Beta", "claude", "#5b5bd6", "blank", null));
            Assert.False(rail.ShowSingleBotAvatar);
            Assert.True(rail.ShowBotAvatarGrid);
            Assert.Null(rail.SingleBotAvatar);
            Assert.Equal(2, rail.BotAvatars.Count);

            var b3 = bots.CreateBot(new NewBotRequest("Gamma", "claude", "#d97757", "blank", null));
            var b4 = bots.CreateBot(new NewBotRequest("Delta", "claude", "#64748b", "blank", null));
            Assert.Equal(4, rail.BotAvatars.Count);

            // 5th bot: overflow is omitted, rail keeps only the first 4 avatars.
            var b5 = bots.CreateBot(new NewBotRequest("Epsilon", "claude", "#1e293b", "blank", null));
            Assert.Equal(5, bots.Bots.Count);
            Assert.Equal(ProjectRailViewModel.MaxBotRailAvatars, rail.BotAvatars.Count);
            Assert.Equal(new[] { b5.Id, b4.Id, b3.Id, b2.Id }, rail.BotAvatars.Select(t => t.Id));

            // Deleting back to 1 restores single avatar; deleting last restores empty dashed frame.
            bots.DeleteBot(b5.Id);
            bots.DeleteBot(b4.Id);
            bots.DeleteBot(b3.Id);
            bots.DeleteBot(b2.Id);
            Assert.True(rail.ShowSingleBotAvatar);
            Assert.Equal(b1.Id, rail.SingleBotAvatar?.Id);

            bots.DeleteBot(b1.Id);
            bots.SetBotMode(false);
            Assert.True(rail.ShowEmptyBotFrame);
            Assert.True(rail.ShowEmptyBotDashedFrame);
            Assert.Empty(rail.BotAvatars);
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact, FreshApp]
    public void NewBotDialog_LocalHostShowsOnlyInstalledEnabledAgents()
    {
        var catalog = AppHost.Get<Octopus.Agents.IAgentCatalog>();
        var settings = AppHost.Get<Octopus.Storage.ISettingsStore>();
        var scanner = new FakeAgentScanner("claude", "codex", "opencode");

        // Disable opencode and set codex as default.
        settings.Update(s =>
        {
            s.Agents.DefaultAgentId = "codex";
            s.Agents.Profiles["opencode"] = new AgentProfile { Enabled = false };
        });

        var hostOptions = new List<TKCode.Arc.SelectOption>
        {
            new("local", "Local"),
            new("ssh:devbox", "devbox"),
        };

        var vm = new NewBotDialogViewModel(catalog, scanner, settings, hostOptions: hostOptions, initialHostKey: "local");
        Assert.True(vm.HasAgents);
        Assert.Equal(["claude", "codex"], vm.AgentOptions.Select(o => o.Value?.ToString() ?? "").ToArray());
        Assert.Equal("codex", vm.SelectedAgentId);

        // An SSH alias provides terminal access without a Bot host or an installation scan.
        vm.SelectedHostKey = "ssh:devbox";
        Assert.Empty(vm.AgentOptions);
        Assert.Empty(vm.SelectedAgentId);
        Assert.False(vm.CanCreate);
        Assert.True(vm.IsSshHost);
        Assert.Throws<InvalidOperationException>(() => AppHost.Get<IBotService>().CreateBot(vm.BuildRequest()));

        // Switching back to local restores strictly installed & enabled agents.
        vm.SelectedHostKey = "local";
        Assert.Equal(["claude", "codex"], vm.AgentOptions.Select(o => o.Value?.ToString() ?? "").ToArray());

        // When no agents are installed locally, AgentOptions is empty (never falls back to uninstalled agents).
        var emptyScanner = new FakeAgentScanner();
        var emptyVm = new NewBotDialogViewModel(catalog, emptyScanner, settings);
        Assert.False(emptyVm.HasAgents);
        Assert.Empty(emptyVm.AgentOptions);
        Assert.Equal("", emptyVm.SelectedAgentId);
    }

    [AvaloniaFact, FreshApp]
    public void BotRightPanel_CycleAgent_CyclesOnlyInstalledEnabledAgents()
    {
        var bots = AppHost.Get<IBotService>();
        var settings = AppHost.Get<Octopus.Storage.ISettingsStore>();
        var right = AppHost.Get<BotRightPanelViewModel>();

        // TestApp registers FakeAgentScanner("claude", "opencode", "codex").
        settings.Update(s => s.Agents.Profiles["opencode"] = new AgentProfile { Enabled = false });

        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "blank", "巡检"));
        right.Refresh();

        right.CycleAgentCommand.Execute(null);
        Assert.Equal("codex", bots.Bots.Single(b => b.Id == bot.Id).AgentId);

        right.CycleAgentCommand.Execute(null);
        Assert.Equal("claude", bots.Bots.Single(b => b.Id == bot.Id).AgentId);

        // Dropdown options contain only installed & enabled agents and update BotDefinition on selection.
        Assert.Equal(new[] { "claude", "codex" }, right.AgentOptions.Select(o => o.Value).ToArray());
        right.SelectedAgentId = "codex";
        Assert.Equal("codex", bots.Bots.Single(b => b.Id == bot.Id).AgentId);

        right.SelectedPermissionMode = "read_only";
        Assert.Equal("read_only", bots.Bots.Single(b => b.Id == bot.Id).PermissionMode);

        right.SelectedWhoCanAsk = "anyone";
        Assert.Equal("anyone", bots.Bots.Single(b => b.Id == bot.Id).WhoCanAsk);
    }

    [AvaloniaFact]
    public void ConnectorIcons_LoadRealLogosForAllBuiltInApps_AndRenderCatalogCleanly()
    {
        foreach (var app in BotCatalog.ConnectorApps)
        {
            Assert.True(ConnectorIconStore.Instance.Contains(app.Id), $"Missing logo for connector '{app.Id}'");
            var graphic = ConnectorIconStore.Instance.Get(app.Id);
            Assert.NotNull(graphic);
            Assert.NotEmpty(graphic!.Shapes);
        }

        // Unknown / custom connector ids fall back cleanly to null (badge rendering).
        Assert.Null(ConnectorIconStore.Instance.Get("custom-mcp-url"));

        var bots = AppHost.Get<IBotService>();
        var bot = bots.CreateBot(new NewBotRequest("Logo Bot", "claude", "#3b82d6", "pr", null));
        var catalogVm = new ConnectorCatalogViewModel(bot, bots);
        Assert.Equal(BotCatalog.ConnectorApps.Count + catalogVm.Groups.Count, catalogVm.CatalogItems.Count);
        var catalogView = new ConnectorCatalogView(catalogVm);
        var window = new Window { Width = 680, Height = 520, Content = catalogView };
        window.Show();
        try
        {
            window.UpdateLayout();
            var catalogList = Assert.IsType<ItemsControl>(catalogView.FindControl<ItemsControl>("CatalogList"));
            Assert.IsType<VirtualizingStackPanel>(catalogList.ItemsPanelRoot);
            // Genuine virtualization: realized containers in a 460px viewport must be strictly fewer than all 33 catalog items.
            var realized = catalogList.GetRealizedContainers().Count();
            Assert.True(realized > 0 && realized < catalogVm.CatalogItems.Count,
                $"Expected virtualized subset of containers, got {realized}/{catalogVm.CatalogItems.Count}");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact, FreshApp]
    public void BotAndChatContextMenus_SupportSettingsCopyPathUnreadOpenAndDelete()
    {
        var bots = AppHost.Get<IBotService>();
        var panel = AppHost.Get<BotPanelViewModel>();
        var shell = AppHost.Get<ShellViewModel>();
        var right = AppHost.Get<BotRightPanelViewModel>();

        var bot = bots.CreateBot(new NewBotRequest("西瓜", "claude", "#2f9e63", "blank", null));
        var extraChat = bots.CreateChat(bot.Id, "claude", "Claude Chat")!;

        Assert.Single(panel.BotNodes);
        var node = panel.BotNodes[0];

        // Bot context menu has all 6 expected entries matching the reference design.
        var botButton = new Avalonia.Controls.Button();
        BotContextMenus.AttachBotMenu(botButton, node);
        var botMenu = Assert.IsType<MenuSurface>(TKCode.Arc.ContextMenu.GetMenu(botButton));
        Assert.Equal(6, botMenu.Items.Count);
        Assert.True(Assert.IsType<MenuEntry>(botMenu.Items[5]).IsDestructive);

        // Chat context menu: regular chat has Open, Open in New Window, Rename, and destructive Delete chat; Home chat has Open, Open in New Window, and Rename.
        var extraRow = node.Chats.Single(c => c.ChatId == extraChat.Id);
        var chatButton = new Avalonia.Controls.Button();
        BotContextMenus.AttachChatMenu(chatButton, extraRow);
        var chatMenu = Assert.IsType<MenuSurface>(TKCode.Arc.ContextMenu.GetMenu(chatButton));
        Assert.Equal(4, chatMenu.Items.Count);
        Assert.Equal(Octopus.App.Localization.AppLangResources.Get(Octopus.App.Localization.AppLangResourceKind.BotChatOpen), Assert.IsType<MenuEntry>(chatMenu.Items[0]).Header);
        Assert.Equal(Octopus.App.Localization.AppLangResources.Get(Octopus.App.Localization.AppLangResourceKind.OpenInNewWindow), Assert.IsType<MenuEntry>(chatMenu.Items[1]).Header);
        Assert.Equal(Octopus.App.Localization.AppLangResources.Get(Octopus.App.Localization.AppLangResourceKind.Rename), Assert.IsType<MenuEntry>(chatMenu.Items[2]).Header);
        Assert.True(Assert.IsType<MenuEntry>(chatMenu.Items[3]).IsDestructive);

        var homeRow = node.Chats.Single(c => c.IsHome);
        var homeButton = new Avalonia.Controls.Button();
        BotContextMenus.AttachChatMenu(homeButton, homeRow);
        var homeMenu = Assert.IsType<MenuSurface>(TKCode.Arc.ContextMenu.GetMenu(homeButton));
        Assert.Equal(3, homeMenu.Items.Count);
        Assert.Equal(Octopus.App.Localization.AppLangResources.Get(Octopus.App.Localization.AppLangResourceKind.OpenInNewWindow), Assert.IsType<MenuEntry>(homeMenu.Items[1]).Header);
        Assert.Equal(Octopus.App.Localization.AppLangResources.Get(Octopus.App.Localization.AppLangResourceKind.Rename), Assert.IsType<MenuEntry>(homeMenu.Items[2]).Header);

        // Copy path emits the Bot's home folder path.
        string? copied = null;
        panel.CopyRequested += (_, path) => copied = path;
        node.CopyPathCommand.Execute(null);
        Assert.Equal(bots.GetHomePath(bot), copied);

        // Mark as unread toggles IsUnread, shows unread dot, increments attention count, and clears on OpenChat.
        node.ToggleUnreadCommand.Execute(null);
        Assert.True(panel.BotNodes[0].IsUnread);
        Assert.True(panel.BotNodes[0].ShowUnreadDot);
        Assert.Equal(1, bots.TotalNeedsAttentionCount());

        bots.OpenChat(bot.Id, extraChat.Id);
        Assert.False(panel.BotNodes[0].IsUnread);
        Assert.Equal(0, bots.TotalNeedsAttentionCount());

        // "Bot Settings..." opens the right panel in Bot Settings view.
        shell.IsRightPanelOpen = false;
        panel.BotNodes[0].OpenSettingsCommand.Execute(null);
        Assert.True(shell.IsRightPanelOpen);
        Assert.True(right.IsHomeSettings);

        // Deleting a non-home chat via right-click command removes it.
        extraRow.DeleteChatCommand.Execute(null);
        Assert.Single(panel.BotNodes[0].Chats);
        Assert.True(panel.BotNodes[0].Chats[0].IsHome);
    }

    [AvaloniaFact]
    public async Task BotConnectorOAuth_DiscoversRegistersExchangesAndRefreshesTokens()
    {
        var secrets = new Octopus.Platform.MemorySecretStore();
        var issuedCode = "auth-code-linear-42";
        string? registeredRedirect = null;
        string? expectedChallenge = null;
        string? lastGrantType = null;

        var handler = new StubHttpHandler(async (req, ct) =>
        {
            var url = req.RequestUri!.AbsoluteUri;
            if (url == "https://mcp.demo.test/mcp")
            {
                var resp = new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized);
                resp.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    """Bearer realm="OAuth", resource_metadata="https://mcp.demo.test/.well-known/oauth-protected-resource/mcp", scope="read write" """);
                return resp;
            }

            if (url == "https://mcp.demo.test/.well-known/oauth-protected-resource/mcp")
            {
                return JsonResponse("""{"resource":"https://mcp.demo.test/mcp","authorization_servers":["https://auth.demo.test"],"scopes_supported":["read","write"]}""");
            }

            if (url == "https://auth.demo.test/.well-known/oauth-authorization-server")
            {
                return JsonResponse("""{"issuer":"https://auth.demo.test","authorization_endpoint":"https://auth.demo.test/authorize","token_endpoint":"https://auth.demo.test/token","registration_endpoint":"https://auth.demo.test/register","token_endpoint_auth_methods_supported":["none"],"code_challenge_methods_supported":["S256"]}""");
            }

            if (url == "https://auth.demo.test/register" && req.Method == HttpMethod.Post)
            {
                var body = await req.Content!.ReadAsStringAsync(ct);
                using var doc = System.Text.Json.JsonDocument.Parse(body);
                registeredRedirect = doc.RootElement.GetProperty("redirect_uris")[0].GetString();
                return JsonResponse("""{"client_id":"dyn-client-123","token_endpoint_auth_method":"none"}""", System.Net.HttpStatusCode.Created);
            }

            if (url == "https://auth.demo.test/token" && req.Method == HttpMethod.Post)
            {
                var form = BotMcpOAuthClient.ParseQueryString(await req.Content!.ReadAsStringAsync(ct));
                lastGrantType = form["grant_type"];
                if (lastGrantType == "authorization_code")
                {
                    Assert.Equal(issuedCode, form["code"]);
                    Assert.Equal("dyn-client-123", form["client_id"]);
                    Assert.Equal(registeredRedirect, form["redirect_uri"]);
                    Assert.Equal(expectedChallenge, BotMcpOAuthClient.ComputeS256Challenge(form["code_verifier"]));
                    Assert.Equal("https://mcp.demo.test/mcp", form["resource"]);
                    return JsonResponse("""{"access_token":"oauth-access-v1","refresh_token":"oauth-refresh-v1","expires_in":3600}""");
                }
                if (lastGrantType == "refresh_token")
                {
                    Assert.Equal("oauth-refresh-v1", form["refresh_token"]);
                    Assert.Equal("dyn-client-123", form["client_id"]);
                    return JsonResponse("""{"access_token":"oauth-access-v2","refresh_token":"oauth-refresh-v2","expires_in":3600}""");
                }
            }

            return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        using var callbackClient = new HttpClient();
        var opener = new CallbackDrivingOpener(authUrl =>
        {
            var qIdx = authUrl.IndexOf('?');
            var q = BotMcpOAuthClient.ParseQueryString(authUrl[(qIdx + 1)..]);
            expectedChallenge = q["code_challenge"];
            Assert.Equal("S256", q["code_challenge_method"]);
            Assert.Equal("read write", q["scope"]);
            var redirectUri = q["redirect_uri"];
            var state = q["state"];
            _ = Task.Run(async () =>
            {
                var callbackUrl = $"{redirectUri}?code={Uri.EscapeDataString(issuedCode)}&state={Uri.EscapeDataString(state)}";
                using var cbResp = await callbackClient.GetAsync(callbackUrl);
                Assert.True(cbResp.IsSuccessStatusCode);
            });
            return true;
        });

        var runtime = new BotConnectorRuntime(secrets, opener, http);
        var signIn = await runtime.SignInOAuthAsync("bot-1", "conn-1", "https://mcp.demo.test/mcp");
        Assert.True(signIn.Succeeded, signIn.Error);
        Assert.NotNull(signIn.Credential);
        Assert.Equal("oauth-access-v1", signIn.Credential!.AccessToken);
        Assert.Equal("authorization_code", lastGrantType);

        // Runtime returns the active access token and builds ACP Authorization header cleanly.
        Assert.Equal("oauth-access-v1", await runtime.GetTokenAsync("bot-1", "conn-1"));
        var bot = new BotDefinition
        {
            Id = "bot-1",
            Connectors =
            [
                new BotConnectorBinding
                {
                    Id = "conn-1",
                    AppId = "linear",
                    DisplayName = "Linear",
                    Url = "https://mcp.demo.test/mcp",
                    Transport = "http",
                    AuthMode = "oauth",
                    HasSecret = true,
                    Enabled = true,
                }
            ]
        };
        var servers = await runtime.BuildAcpMcpServersAsync(bot);
        Assert.Equal("Bearer oauth-access-v1", Assert.Single(servers).Headers["Authorization"]);

        // Simulate an expiring credential and verify transparent refresh_token rotation.
        var expired = signIn.Credential with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-30) };
        await runtime.SetOAuthCredentialAsync("bot-1", "conn-1", expired);

        var refreshedToken = await runtime.GetTokenAsync("bot-1", "conn-1");
        Assert.Equal("oauth-access-v2", refreshedToken);
        Assert.Equal("refresh_token", lastGrantType);

        // Refreshed credential is persisted back to ISecretStore.
        var storedRaw = await secrets.GetAsync(BotConnectorRuntime.SecretService, BotConnectorRuntime.SecretName("bot-1", "conn-1"));
        Assert.True(BotOAuthCredential.TryDeserialize(storedRaw, out var persisted));
        Assert.Equal("oauth-access-v2", persisted!.AccessToken);
        Assert.Equal("oauth-refresh-v2", persisted.RefreshToken);
    }

    [AvaloniaFact]
    public void BotRightPanel_ConnectorsCard_RendersOAuthAndExpandedEditorWithoutOverflow()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();
        var bot = bots.CreateBot(new NewBotRequest("OAuth Bot", "claude", "#5b5bd6", "blank", null));
        bots.AddConnector(bot.Id, "linear");
        bots.AddConnector(bot.Id, "datadog");

        right.TabKey = "connectors";
        right.Refresh();

        Assert.Equal(2, right.Connectors.Count);
        var linear = right.Connectors.Single(c => c.AppId == "linear");
        Assert.True(linear.IsOAuthPreferred);
        Assert.True(linear.ShowQuickOAuthBar);
        Assert.True(linear.CanUseOAuth);

        linear.ToggleEditCommand.Execute(null);
        Assert.True(linear.IsEditing);
        Assert.False(linear.ShowQuickOAuthBar);

        var view = new BotRightPanelView { DataContext = right };
        var win = new Window { Width = 310, Height = 640, Content = view };
        win.Show();
        try
        {
            win.UpdateLayout();
            Assert.True(view.Bounds.Width <= 310.5);
            var connectorsList = Assert.IsType<ItemsControl>(view.FindControl<ItemsControl>("ConnectorsList"));
            Assert.IsType<VirtualizingStackPanel>(connectorsList.ItemsPanelRoot);
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact]
    public async Task DomesticConnectors_SupportFeishuPostOAuthDiscovery_AndApiKeyTemplateResolution()
    {
        // 1. Verify domestic catalog definitions & URL variable behavior
        var feishu = BotCatalog.FindConnectorApp("feishu")!;
        Assert.Equal("https://mcp.feishu.cn/mcp", BotCatalog.ResolveMcpUrl(feishu));
        Assert.Equal("oauth", feishu.AuthMode);
        Assert.Equal("飞书", feishu.DisplayName(isZh: true));
        Assert.Equal("Feishu", feishu.DisplayName(isZh: false));

        var tencentDocs = BotCatalog.FindConnectorApp("tencentdocs")!;
        Assert.Equal("https://docs.qq.com/openapi/mcp", BotCatalog.ResolveMcpUrl(tencentDocs));
        Assert.Equal("oauth", tencentDocs.AuthMode);

        var gitee = BotCatalog.FindConnectorApp("gitee")!;
        Assert.Equal("https://api.gitee.com/mcp", BotCatalog.ResolveMcpUrl(gitee));
        Assert.Equal("bearer", gitee.AuthMode);

        var yunxiao = BotCatalog.FindConnectorApp("yunxiao")!;
        Assert.Equal("https://openapi-rdc.aliyuncs.com/ai/mcp", BotCatalog.ResolveMcpUrl(yunxiao));

        var jihulab = BotCatalog.FindConnectorApp("jihulab")!;
        Assert.Equal("https://jihulab.com/api/v4/mcp", BotCatalog.ResolveMcpUrl(jihulab));
        Assert.Equal("oauth", jihulab.AuthMode);

        // Map connectors require an API key before resolving to a valid URL (never write broken "?key=" to .mcp.json)
        var amap = BotCatalog.FindConnectorApp("amap")!;
        Assert.Null(BotCatalog.ResolveMcpUrl(amap));
        Assert.Equal("https://mcp.amap.com/mcp?key=amap-key-123", BotCatalog.ResolveMcpUrl(amap, "amap-key-123"));

        var baidu = BotCatalog.FindConnectorApp("baidumap")!;
        Assert.Null(BotCatalog.ResolveMcpUrl(baidu));
        Assert.Equal("https://mcp.map.baidu.com/mcp?ak=bd-ak-456", BotCatalog.ResolveMcpUrl(baidu, "bd-ak-456"));

        var tencentMap = BotCatalog.FindConnectorApp("tencentmap")!;
        Assert.Null(BotCatalog.ResolveMcpUrl(tencentMap));
        Assert.Equal("https://mcp.map.qq.com/mcp?key=qq-key-789&format=0", BotCatalog.ResolveMcpUrl(tencentMap, "qq-key-789"));

        var luckin = BotCatalog.FindConnectorApp("luckin")!;
        Assert.Equal("https://gwmcp.lkcoffee.com/order/user/mcp", BotCatalog.ResolveMcpUrl(luckin));
        Assert.Equal("http", luckin.Transport);
        Assert.Equal("bearer", luckin.AuthMode);
        Assert.Equal("瑞幸咖啡", luckin.DisplayName(isZh: true));
        Assert.Contains("queryProductDetailInfo", luckin.AgentInstructions!);
        Assert.Contains("couponCodeList", luckin.AgentInstructions!);
        Assert.Contains("payOrderQrCodeUrl", luckin.AgentInstructions!);

        // 2. Verify Feishu-style POST-only 401 WWW-Authenticate discovery + cross-origin path issuer metadata
        var handler = new StubHttpHandler((req, _) =>
        {
            var url = req.RequestUri!.AbsoluteUri;
            if (url == "https://mcp.feishu.cn/mcp" && req.Method == HttpMethod.Get)
            {
                return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
            }
            if (url == "https://mcp.feishu.cn/mcp" && req.Method == HttpMethod.Post)
            {
                var resp = new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized);
                resp.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    """Bearer realm="mcp", resource_metadata="https://mcp.feishu.cn/.well-known/oauth-protected-resource/mcp", scope="mcp-tool:docs:search-doc offline_access" """);
                return Task.FromResult(resp);
            }
            if (url == "https://mcp.feishu.cn/.well-known/oauth-protected-resource/mcp")
            {
                return Task.FromResult(JsonResponse("""{"resource":"https://mcp.feishu.cn/mcp","authorization_servers":["https://accounts.feishu.cn/mcp"]}"""));
            }
            if (url == "https://accounts.feishu.cn/.well-known/oauth-authorization-server/mcp")
            {
                return Task.FromResult(JsonResponse("""{"issuer":"https://accounts.feishu.cn/mcp","authorization_endpoint":"https://accounts.feishu.cn/oauth/v2/mcp/authorize","token_endpoint":"https://accounts.feishu.cn/oauth/v3/token","registration_endpoint":"https://open.feishu.cn/open-apis/app/v1/dcr","token_endpoint_auth_methods_supported":["none"]}"""));
            }
            return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        var oauth = new BotMcpOAuthClient(http, _ => true);
        var meta = await oauth.DiscoverAsync(new Uri("https://mcp.feishu.cn/mcp"));
        Assert.NotNull(meta);
        Assert.Equal("https://accounts.feishu.cn/oauth/v2/mcp/authorize", meta!.AuthorizationEndpoint);
        Assert.Equal("https://accounts.feishu.cn/oauth/v3/token", meta.TokenEndpoint);
        Assert.Equal("https://open.feishu.cn/open-apis/app/v1/dcr", meta.RegistrationEndpoint);
        Assert.Equal("https://mcp.feishu.cn/mcp", meta.Resource);
        Assert.Equal("mcp-tool:docs:search-doc offline_access", meta.Scope);
    }

    private static System.Net.Http.HttpResponseMessage JsonResponse(string json, System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }

    private sealed class CallbackDrivingOpener(Func<string, bool> onOpenUrl) : IFileOpener
    {
        public void Reveal(string path) { }
        public void Open(string path) { }
        public bool OpenUrl(string url) => onOpenUrl(url);
    }

    [AvaloniaFact]
    public void BotNotificationSwitches_ControlPermissionCompletedAndFailedNotifications()
    {
        var window = new MainWindow();
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        try
        {
            var bots = AppHost.Get<IBotService>();
            var activity = AppHost.Get<Octopus.App.Activity.IItemActivityService>();
            var notifier = AppHost.Get<Octopus.App.Activity.AgentAttentionNotifier>();
            var right = AppHost.Get<BotRightPanelViewModel>();

            var delivered = new List<Octopus.App.Activity.BotNotificationRecord>();
            notifier.BotNotificationShown += delivered.Add;
            notifier.Start();

            var bot = bots.CreateBot(new NewBotRequest("通知测试", "claude", "#2f9e63", "blank", "通知测试"));
            var chatId = bot.HomeChatId!;

            // Move user out of bot mode so notifications are not suppressed as "currently viewed".
            bots.SetBotMode(false);
            right.Refresh();

            // 1. All three switches enabled (default): Waiting, Done, Error each notify.
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Waiting);
            Frames.Pump();
            Assert.Single(delivered, d => d.Kind == Octopus.App.Activity.BotNotificationKind.NeedsPermission && d.TargetId == chatId);
            Assert.Contains(
                ToastHost.GetStack(window)!.GetVisualDescendants().OfType<TextBlock>(),
                t => t.Text?.Contains("通知测试") == true);

            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Idle);
            Assert.Single(delivered, d => d.Kind == Octopus.App.Activity.BotNotificationKind.TaskCompleted && d.TargetId == chatId);

            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Error);
            Assert.Single(delivered, d => d.Kind == Octopus.App.Activity.BotNotificationKind.UnableToComplete && d.TargetId == chatId);

            // Cancelled turn should NOT fire TaskCompleted even when NotifyTaskCompleted is true.
            delivered.Clear();
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportCancelled(chatId);
            Assert.DoesNotContain(delivered, d => d.Kind == Octopus.App.Activity.BotNotificationKind.TaskCompleted);

            // 2. Disable each switch via BotRightPanelViewModel and verify none of them deliver.
            right.NotifyNeedsPermission = false;
            right.NotifyTaskCompleted = false;
            right.NotifyUnableToComplete = false;
            delivered.Clear();

            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Waiting);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Idle);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Error);
            Assert.Empty(delivered);

            // 3. Re-enable selectively: only the enabled one fires.
            right.NotifyTaskCompleted = true;
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Waiting);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Idle);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Working);
            activity.ReportStatus(chatId, Octopus.App.Activity.ItemActivity.Error);
            var only = Assert.Single(delivered);
            Assert.Equal(Octopus.App.Activity.BotNotificationKind.TaskCompleted, only.Kind);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact, FreshApp]
    public void BotPanel_GroupsBotsByGroupLabel_AndSupportsDuplicateNames()
    {
        var bots = AppHost.Get<IBotService>();
        var panel = AppHost.Get<BotPanelViewModel>();

        // Same bot name in two different groups: the group label is what tells them apart.
        var planA = bots.CreateBot(new NewBotRequest("策划", "claude", "#2f9e63", "blank", null, Group: "项目A"));
        var planB = bots.CreateBot(new NewBotRequest("策划", "claude", "#3b82d6", "blank", null, Group: "项目B"));
        var loose = bots.CreateBot(new NewBotRequest("临时", "claude", "#5b5bd6", "blank", null));

        Assert.Equal("项目A", planA.Group);
        Assert.Equal("项目B", planB.Group);
        Assert.Null(loose.Group);

        // Section layout: ungrouped bots first, then one section per group label in first-encounter order
        // (the bot list is newest-first, so 项目B — created last — is encountered before 项目A).
        Assert.Equal(3, panel.BotCount);
        Assert.Equal(3, panel.BotSections.Count);
        Assert.False(panel.BotSections[0].ShowHeader);
        Assert.Equal("临时", panel.BotSections[0].Bots.Single().Name);
        Assert.Equal(new[] { "项目B", "项目A" }, panel.BotSections.Select(s => s.Header).Skip(1).ToArray());
        Assert.Equal(planB.Id, panel.BotSections[1].Bots.Single().BotId);
        Assert.Equal(planA.Id, panel.BotSections[2].Bots.Single().BotId);
        Assert.All(panel.BotSections.Skip(1), s => Assert.True(s.ShowHeader));

        // Flat accessor still exposes every node in display order.
        Assert.Equal(3, panel.BotNodes.Count);

        // Moving a bot into an existing group re-partitions the panel.
        bots.UpdateBotSettings(loose.Id, b => b.Group = "项目A");
        Assert.Equal(2, panel.BotSections.Count);
        Assert.Equal(new[] { "项目A", "项目B" }, panel.BotSections.Select(s => s.Header).ToArray());
        Assert.Equal(2, panel.BotSections[0].Bots.Count);
        Assert.Contains(panel.BotSections[0].Bots, n => n.BotId == loose.Id);

        // Clearing the group moves the bot back to the ungrouped section.
        bots.UpdateBotSettings(loose.Id, b => b.Group = null);
        Assert.Equal(3, panel.BotSections.Count);
        Assert.False(panel.BotSections[0].ShowHeader);
        Assert.Single(panel.BotSections[0].Bots);
        Assert.Equal(2, panel.BotSections[1].Bots.Count + panel.BotSections[2].Bots.Count);

        // Search still matches bots inside grouped sections.
        panel.SearchQuery = "临时";
        Assert.Single(panel.BotNodes);
        panel.SearchQuery = "";
    }

    [AvaloniaFact, FreshApp]
    public void BotRightPanel_EditsGroupAndWorkingDirectory_ThroughSettings()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();

        var colleague = bots.CreateBot(new NewBotRequest("同事", "claude", "#3b82d6", "blank", null, Group: "项目A"));
        var bot = bots.CreateBot(new NewBotRequest("验收员", "claude", "#2f9e63", "blank", null,
            WorkingDirectory: "/tmp/gamecrew-verify"));
        right.Refresh();

        Assert.Equal("/tmp/gamecrew-verify", right.BotWorkingDirectory);
        Assert.Equal("", right.SelectedBotGroup);

        // The dropdown derives options from groups bots already use, plus "no group".
        Assert.Equal("", right.BotGroupOptions[0].Value?.ToString());
        Assert.Contains(right.BotGroupOptions, o => string.Equals(o.Value?.ToString(), "项目A", StringComparison.Ordinal));

        // Picking a group in the dropdown persists it on the bot.
        right.SelectedBotGroup = "项目A";
        Assert.Equal("项目A", bots.Bots.Single(b => b.Id == bot.Id).Group);

        // Picking "no group" clears the persisted group.
        right.SelectedBotGroup = "";
        Assert.Null(bots.Bots.Single(b => b.Id == bot.Id).Group);
        Assert.Equal("项目A", bots.Bots.Single(b => b.Id == colleague.Id).Group);

        // Chat items created afterwards pick up the bot's working directory instead of the home path.
        var chat = bots.CreateChat(bot.Id);
        var item = bots.GetGroupMemberBackingItem(bot.Id, chat!.Id);
        Assert.NotNull(item);
        Assert.Equal("/tmp/gamecrew-verify", item.WorkingDirectory);

        // Changing the working directory propagates to already-created chat items.
        right.BotWorkingDirectory = "/tmp/gamecrew-verify-2";
        Assert.Equal("/tmp/gamecrew-verify-2", bots.GetGroupMemberBackingItem(bot.Id, chat.Id)?.WorkingDirectory);
    }

    [AvaloniaFact]
    public void BotSettingsPage_GroupDropdownAndWorkingDirectoryInput_DisplayAndCommit()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();

        var bot = bots.CreateBot(new NewBotRequest("设置验证", "claude", "#2f9e63", "blank", null,
            WorkingDirectory: "/tmp/gamecrew-ui", Group: "已有组"));
        right.TabKey = "home";
        right.IsSettingsOpen = true;
        right.Refresh();

        var view = new BotRightPanelView { DataContext = right };
        var win = new Window { Width = 310, Height = 640, Content = view };
        win.Show();
        try
        {
            win.UpdateLayout();

            var groupSelect = view.FindControl<Octopus.App.Common.SearchableSelect>("BotGroupSelect");
            Assert.NotNull(groupSelect);
            Assert.Equal("已有组", groupSelect!.SelectedValue?.ToString());

            var wdInput = view.FindControl<TKCode.Arc.Input>("BotWorkingDirectoryInput")!;

            // Display path: a persisted working directory must show up in the input.
            Assert.Equal("/tmp/gamecrew-ui", wdInput!.Text);

            // Commit path: moving focus away (e.g. clicking the back chevron) persists the typed text.
            wdInput.Text = "/tmp/gamecrew-ui-2";
            var backButton = view.FindControl<Avalonia.Controls.Button>("SettingsBackButton");
            Assert.NotNull(backButton);
            wdInput.Focus();
            backButton!.Focus();
            win.UpdateLayout();
            Assert.Equal("/tmp/gamecrew-ui-2", bots.Bots.Single(b => b.Id == bot.Id).WorkingDirectory);
            Assert.Equal("/tmp/gamecrew-ui-2", wdInput.Text);
        }
        finally
        {
            win.Close();
        }
    }


    [AvaloniaFact]
    public void BotSettingsPage_EnterKeyCommitsImmediately()
    {
        var bots = AppHost.Get<IBotService>();
        var right = AppHost.Get<BotRightPanelViewModel>();
        var bot = bots.CreateBot(new NewBotRequest("回车验证", "claude", "#2f9e63", "blank", null));
        right.TabKey = "home";
        right.IsSettingsOpen = true;
        right.Refresh();

        var view = new BotRightPanelView { DataContext = right };
        var win = new Window { Width = 310, Height = 640, Content = view };
        win.Show();
        try
        {
            win.UpdateLayout();
            var wdInput = view.FindControl<TKCode.Arc.Input>("BotWorkingDirectoryInput")!;
            wdInput.Focus();
            wdInput.Text = "/tmp/enter-commit";

            // Enter alone (no click anywhere) must persist the typed value.
            wdInput.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
                Key = Key.Enter,
            });
            win.UpdateLayout();

            Assert.Equal("/tmp/enter-commit", bots.Bots.Single(b => b.Id == bot.Id).WorkingDirectory);
            Assert.Equal("/tmp/enter-commit", right.BotWorkingDirectory);
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact, FreshApp]
    public async Task BotPanel_NewCategoryCommand_AssignsGroupToSelectedBots()
    {
        var bots = AppHost.Get<IBotService>();
        var panel = AppHost.Get<BotPanelViewModel>();
        var dialogs = AppHost.Get<FakeDialogService>();

        var a = bots.CreateBot(new NewBotRequest("策划甲", "claude", "#2f9e63", "blank", null));
        var b = bots.CreateBot(new NewBotRequest("策划乙", "claude", "#3b82d6", "blank", null));
        var c = bots.CreateBot(new NewBotRequest("程序", "claude", "#5b5bd6", "blank", null, Group: "已有组"));

        dialogs.NextBotCategory = new BotCategoryDialogResult("新分组", [a.Id, b.Id]);
        await panel.NewCategoryCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.NewBotCategoryAsked);
        Assert.Equal("新分组", bots.Bots.Single(x => x.Id == a.Id).Group);
        Assert.Equal("新分组", bots.Bots.Single(x => x.Id == b.Id).Group);
        Assert.Equal("已有组", bots.Bots.Single(x => x.Id == c.Id).Group);

        var section = panel.BotSections.Single(s => s.Header == "新分组");
        Assert.Equal(2, section.Bots.Count);
        Assert.True(section.IsExpanded);
    }

    [AvaloniaFact, FreshApp]
    public void BotPanel_SectionsCollapseAndRememberStateAcrossRebuilds()
    {
        var bots = AppHost.Get<IBotService>();
        var panel = AppHost.Get<BotPanelViewModel>();

        var a = bots.CreateBot(new NewBotRequest("甲", "claude", "#2f9e63", "blank", null, Group: "组一"));
        var b = bots.CreateBot(new NewBotRequest("乙", "claude", "#3b82d6", "blank", null, Group: "组二"));
        var loose = bots.CreateBot(new NewBotRequest("散", "claude", "#5b5bd6", "blank", null));

        var sectionOne = panel.BotSections.Single(s => s.Header == "组一");
        Assert.True(sectionOne.IsExpanded);

        // Collapse via the header command.
        sectionOne.ToggleCommand.Execute(null);
        Assert.False(sectionOne.IsExpanded);

        // An unrelated bot change rebuilds the tree; collapse state must survive.
        bots.SetBotPaused(loose.Id, true);
        var rebuiltOne = panel.BotSections.Single(s => s.Header == "组一");
        Assert.False(rebuiltOne.IsExpanded);
        var rebuiltTwo = panel.BotSections.Single(s => s.Header == "组二");
        Assert.True(rebuiltTwo.IsExpanded);
        Assert.Single(panel.BotSections[0].Bots);

        // Search forces collapsed sections open so matches stay visible.
        panel.SearchQuery = "甲";
        Assert.True(panel.BotSections.Single(s => s.Header == "组一").IsExpanded);
        panel.SearchQuery = "";
        Assert.False(panel.BotSections.Single(s => s.Header == "组一").IsExpanded);

        // Collapsed section still contributes its bot to the flat accessor.
        Assert.Equal(3, panel.BotNodes.Count);
        Assert.Contains(panel.BotNodes, n => n.BotId == a.Id);
    }

    [Fact]
    public void BotCategoryDialog_NameChangeRaisesValidationAndEnablesConfirm()
    {
        var bot = new BotDefinition { Name = "独立", AgentId = "claude" };
        var model = new BotCategoryDialogViewModel([bot]);
        var raised = 0;
        model.ValidationChanged += (_, _) => raised++;

        Assert.False(model.CanConfirm);
        model.Name = "项目A";

        Assert.Equal(1, raised);
        Assert.True(model.CanConfirm);
    }

    [AvaloniaFact, FreshApp]
    public void BotService_Load_SurvivesInaccessibleBotHomeDirectory()
    {
        var bots = AppHost.Get<IBotService>();
        var bot = bots.CreateBot(new NewBotRequest("Permission Guard", "claude", "#2f9e63", "blank", null));

        // Remove the generated bots directory and replace .octopus/bots with a blocking file
        // (or read-only parent on Unix) so BotHomeManager.EnsureHome throws IOException/UnauthorizedAccessException.
        var botsRoot = bots.Home.BotsRootDirectory;
        if (Directory.Exists(botsRoot))
        {
            Directory.Delete(botsRoot, recursive: true);
        }

        File.WriteAllText(botsRoot, "blocking-file");
        try
        {
            bots.Load();
            Assert.Contains(bots.Bots, b => b.Id == bot.Id);
            Assert.NotNull(bots.GetBackingProject(bot));
        }
        finally
        {
            if (File.Exists(botsRoot))
            {
                File.Delete(botsRoot);
            }
        }
    }

}
