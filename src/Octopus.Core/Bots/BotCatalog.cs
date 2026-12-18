namespace Octopus.Core.Bots;

/// <summary>A built-in starter template offered when creating a new Bot.</summary>
public sealed record BotTemplateDefinition(
    string Id,
    string DefaultName,
    string EnglishName,
    string DefaultSoulZh,
    string DefaultSoulEn,
    string Color,
    string IconName);

/// <summary>A category in the Bot Connector Catalog dialog ("添加到 &lt;Bot&gt;").</summary>
public sealed record ConnectorCategoryDefinition(
    string Id,
    string NameZh,
    string NameEn,
    string IconName);

/// <summary>Optional URL template parameter for a Remote MCP connector (e.g. GitLab host or Datadog site).</summary>
public sealed record ConnectorUrlVariable(
    string Key,
    string LabelZh,
    string LabelEn,
    string DefaultValue,
    string Placeholder,
    IReadOnlyList<string>? Choices = null);

/// <summary>An external app or integration available in the Bot Connector Catalog.</summary>
public sealed record ConnectorAppDefinition(
    string Id,
    string Name,
    string CategoryId,
    string DescriptionZh,
    string DescriptionEn,
    string AccentColor,
    string BadgeText,
    string IconName,
    bool ViaComposio = false,
    string? McpUrl = null,
    string Transport = "http",
    string AuthMode = "oauth",
    ConnectorUrlVariable? UrlVariable = null,
    string? NameZh = null,
    string? AgentInstructions = null,
    string? TokenUrl = null)
{
    public string DisplayName(bool isZh) => isZh && !string.IsNullOrWhiteSpace(NameZh) ? NameZh! : Name;
}

/// <summary>Built-in Bot templates, avatar palette, and connector catalog.</summary>
public static class BotCatalog
{
    public static IReadOnlyList<string> AvatarPalette { get; } =
    [
        "#93c5fd",
        "#5b5bd6",
        "#c4b5fd",
        "#f9a8d4",
        "#fdba74",
        "#fde047",
        "#86efac",
        "#5eead4",
        "#2f9e63",
        "#3b82d6",
        "#64748b",
        "#1e293b",
    ];

    /// <summary>Built-in Lucide icon presets selectable in the Bot Avatar Picker carousel.</summary>
    public static IReadOnlyList<string> AvatarIcons { get; } =
    [
        "",
        "Bot",
        "Sparkles",
        "Cat",
        "Dog",
        "Bird",
        "Bug",
        "Cpu",
        "Terminal",
        "Shield",
        "Compass",
        "Flame",
    ];

    public static IReadOnlyList<BotTemplateDefinition> Templates { get; } =
    [
        new("blank", "", "", "", "", "#5b5bd6", "Sparkles"),
        new(
            "pr",
            "PR 审查员",
            "PR Reviewer",
            "盯住仓库里新开的 PR 和失败的 CI，给出简洁、可执行的审查意见，需要合并或改动前先向我确认。",
            "Watch new pull requests and failing CI runs, post concise actionable reviews, and ask before merging or pushing changes.",
            "#3b82d6",
            "GitPullRequest"),
        new(
            "ci",
            "巡检值班",
            "On-call Watcher",
            "定期检查构建、告警和关键服务健康状态，只在我需要介入时打扰我，平时保持静默。",
            "Monitor builds, alerts, and service health on a schedule; stay quiet when healthy and escalate only when action is needed.",
            "#d97757",
            "Activity"),
        new(
            "daily",
            "日报助手",
            "Daily Digest",
            "汇总昨天合并的提交、还在等我审的 PR 和待处理问题，每天早上给我一份简短清单。",
            "Summarize merged commits, PRs waiting on me, and open blockers into a concise morning digest.",
            "#2f9e63",
            "CalendarClock"),
    ];

    public static IReadOnlyList<ConnectorCategoryDefinition> ConnectorCategories { get; } =
    [
        new("all", "所有应用", "All apps", "LayoutGrid"),
        new("coding", "编程", "Coding", "Code"),
        new("chat", "聊天", "Chat", "MessageSquare"),
        new("monitoring", "监控", "Monitoring", "Activity"),
        new("docs", "文档和项目", "Docs & Projects", "FileText"),
        new("mail", "邮件和会议", "Mail & Meetings", "Mail"),
        new("support", "销售和支持", "Sales & Support", "Store"),
        new("maps", "地图与位置", "Maps & Location", "MapPin"),
        new("life", "生活服务", "Life", "Coffee"),
        new("composio", "通过 Composio", "Via Composio", "Plug"),
    ];

    public static IReadOnlyList<ConnectorAppDefinition> ConnectorApps { get; } =
    [
        // Coding (12) — official Remote MCP endpoints
        new("github", "GitHub", "coding", "议题和 PR 中的提及与事件", "Mentions and events in issues and PRs", "#24292e", "GH", "GitBranch",
            McpUrl: "https://api.githubcopilot.com/mcp/", Transport: "http", AuthMode: "bearer", TokenUrl: "https://github.com/settings/personal-access-tokens/new"),
        new("gitee", "Gitee", "coding", "管理码云代码仓库、Issue 与 Pull Request", "Manage Gitee repositories, issues and pull requests", "#c71d23", "GT", "GitBranch",
            McpUrl: "https://api.gitee.com/mcp", Transport: "http", AuthMode: "bearer", NameZh: "Gitee 码云", TokenUrl: "https://gitee.com/profile/personal_access_tokens"),
        new("yunxiao", "Aliyun Yunxiao", "coding", "访问云效 Codeup 代码库、Projex 协作与 Flow 流水线", "Access Yunxiao Codeup repos, Projex and Flow pipelines", "#ff6a00", "YX", "Cloud",
            McpUrl: "https://openapi-rdc.aliyuncs.com/ai/mcp", Transport: "http", AuthMode: "bearer", NameZh: "阿里云云效", TokenUrl: "https://account-devops.aliyun.com/settings/personalAccessToken"),
        new("jihulab", "JihuLab", "coding", "连接极狐 GitLab，处理议题、合并请求与流水线", "Connect JihuLab for issues, merge requests and pipelines", "#fc6d26", "JH", "GitMerge",
            McpUrl: "https://jihulab.com/api/v4/mcp", Transport: "http", AuthMode: "oauth", NameZh: "极狐 GitLab"),
        new("vercel", "Vercel", "coding", "查看部署状态并读取构建日志", "Check deployments and read their logs", "#111111", "▲", "Triangle",
            McpUrl: "https://mcp.vercel.com", Transport: "http", AuthMode: "oauth"),
        new("cloudflare", "Cloudflare", "coding", "管理 Workers、DNS 和账户资源", "Manage Workers, DNS and the rest of an account", "#f38020", "CF", "Cloud",
            McpUrl: "https://mcp.cloudflare.com/mcp", Transport: "http", AuthMode: "oauth"),
        new("supabase", "Supabase", "coding", "查询数据库并管理项目", "Query databases and manage projects", "#3ecf8e", "SB", "Database",
            McpUrl: "https://mcp.supabase.com/mcp", Transport: "http", AuthMode: "oauth"),
        new("neon", "Neon", "coding", "运行 SQL 并管理 Postgres 分支", "Run SQL and manage Postgres branches", "#00e599", "NE", "Server",
            McpUrl: "https://mcp.neon.tech/mcp", Transport: "http", AuthMode: "oauth"),
        new("netlify", "Netlify", "coding", "部署站点并检查构建结果", "Deploy sites and check their builds", "#00c7b7", "NL", "Globe",
            McpUrl: "https://mcp.netlify.com/mcp", Transport: "http", AuthMode: "oauth"),
        new("gitlab", "GitLab", "coding", "读取并更新议题与合并请求", "Read and update issues and merge requests", "#fc6d26", "GL", "GitMerge",
            McpUrl: "https://{host}/api/v4/mcp", Transport: "http", AuthMode: "oauth",
            UrlVariable: new("host", "GitLab 主机", "GitLab Host", "gitlab.com", "gitlab.com")),
        new("context7", "Context7", "coding", "查询最新文档与代码库示例", "Current docs and examples for code libraries", "#22c55e", "C7", "BookOpen",
            McpUrl: "https://mcp.context7.com/mcp", Transport: "http", AuthMode: "none"),
        new("aimlapi", "AI/ML API", "coding", "一个连接器接入 10,000+ AI 工具与模型；查询免费，生成和工具运行按量计费",
            "10,000+ AI tools and models in one connector; lookups are free, generation and tool runs are pay-as-you-go",
            "#1c38ff", "AI", "Sparkles", McpUrl: "https://mcp.aimlapi.com/mcp", Transport: "http", AuthMode: "oauth"),

        // Chat (3)
        new("feishu", "Feishu", "chat", "读写飞书云文档、检索群聊消息与通讯录", "Read & edit Feishu docs, search chats and directory", "#3370ff", "FS", "MessageSquare",
            McpUrl: "https://mcp.feishu.cn/mcp", Transport: "http", AuthMode: "oauth", NameZh: "飞书"),
        new("dingtalk", "DingTalk", "chat", "接入钉钉 MCP 广场，操作钉钉文档、日程与待办", "Connect DingTalk MCP Plaza for docs, calendar and tasks", "#0089ff", "DT", "MessageSquare",
            McpUrl: null, Transport: "http", AuthMode: "bearer", NameZh: "钉钉", TokenUrl: "https://mcp.dingtalk.com"),
        new("slack", "Slack", "chat", "通过 MCP 读写 Slack 频道消息、检索历史与发送通知", "Read and post Slack messages, search history and send notifications via MCP", "#4a154b", "SL", "Hash",
            McpUrl: null, Transport: "http", AuthMode: "bearer", TokenUrl: "https://api.slack.com/apps"),

        // Monitoring (3)
        new("sentry", "Sentry", "monitoring", "跟踪异常告警并分析堆栈", "Track error alerts and inspect stack traces", "#362d59", "SE", "Bug",
            McpUrl: "https://mcp.sentry.dev/mcp", Transport: "http", AuthMode: "oauth"),
        new("datadog", "Datadog", "monitoring", "查询指标、日志和监控告警", "Query metrics, logs and monitors", "#632ca6", "DD", "BarChart3",
            McpUrl: "https://mcp.{site}/v1/mcp", Transport: "http", AuthMode: "oauth",
            UrlVariable: new("site", "Datadog 站点", "Datadog Site", "datadoghq.com", "datadoghq.com",
                ["datadoghq.com", "us3.datadoghq.com", "us5.datadoghq.com", "datadoghq.eu", "ap1.datadoghq.com", "ap2.datadoghq.com", "ddog-gov.com"])),
        new("pagerduty", "PagerDuty", "monitoring", "处理值班告警与事件升级", "Handle on-call incidents and escalations", "#06ac38", "PD", "Bell",
            McpUrl: "https://mcp.pagerduty.com/mcp", Transport: "http", AuthMode: "bearer",
            TokenUrl: "https://docs.pagerduty.com/account-admin/api-access-keys"),

        // Docs & Projects (4)
        new("tencentdocs", "Tencent Docs", "docs", "读取、创建并协作管理腾讯文档", "Read, create and manage Tencent Docs", "#1e6fff", "TD", "FileText",
            McpUrl: "https://docs.qq.com/openapi/mcp", Transport: "http", AuthMode: "oauth", NameZh: "腾讯文档"),
        new("linear", "Linear", "docs", "同步议题分配、状态和评论", "Sync assigned issues, statuses and comments", "#5e6ad2", "LN", "CheckSquare",
            McpUrl: "https://mcp.linear.app/mcp", Transport: "http", AuthMode: "oauth"),
        new("notion", "Notion", "docs", "检索与更新知识库和文档页面", "Search and update wiki pages and databases", "#1f1f1f", "NO", "FileText",
            McpUrl: "https://mcp.notion.com/mcp", Transport: "http", AuthMode: "oauth"),
        new("jira", "Jira", "docs", "跟踪工单状态与冲刺任务", "Track tickets and sprint tasks", "#0052cc", "JR", "Kanban",
            McpUrl: "https://mcp.atlassian.com/v2/mcp", Transport: "http", AuthMode: "oauth"),

        // Mail & Meetings (1)
        new("google", "Google Workspace", "mail", "读取邮件、日历安排与文档", "Work across Gmail, Calendar and Drive", "#4285f4", "G", "Mail",
            McpUrl: null, Transport: "http", AuthMode: "oauth"),

        // Sales & Support (1)
        new("intercom", "Intercom", "support", "跟进客户对话并整理工单", "Follow customer conversations and triage tickets", "#286efa", "IC", "Headphones",
            McpUrl: "https://mcp.intercom.com/mcp", Transport: "http", AuthMode: "oauth"),

        // Maps & Location (3) — domestic official Remote MCP endpoints
        new("amap", "AMap", "maps", "高德地理编码、POI 搜索、天气与路径规划", "AMap geocoding, POI search, weather and route planning", "#2e7cf6", "AM", "MapPin",
            McpUrl: "https://mcp.amap.com/mcp?key={key}", Transport: "http", AuthMode: "apikey",
            UrlVariable: new("key", "高德 API Key", "AMap API Key", "", "高德开放平台 Web 服务 Key"), NameZh: "高德地图",
            TokenUrl: "https://console.amap.com/dev/key/app"),
        new("baidumap", "Baidu Maps", "maps", "百度地点检索、地理编码、天气与路线规划", "Baidu place search, geocoding, weather and route planning", "#3385ff", "BM", "MapPin",
            McpUrl: "https://mcp.map.baidu.com/mcp?ak={ak}", Transport: "http", AuthMode: "apikey",
            UrlVariable: new("ak", "百度地图 AK", "Baidu Maps AK", "", "百度地图开放平台服务端 AK"), NameZh: "百度地图",
            TokenUrl: "https://lbsyun.baidu.com/apiconsole/key"),
        new("tencentmap", "Tencent Maps", "maps", "腾讯位置服务地址解析、周边搜索与路径规划", "Tencent address parsing, nearby search and route planning", "#1e80ff", "TM", "MapPin",
            McpUrl: "https://mcp.map.qq.com/mcp?key={key}&format=0", Transport: "http", AuthMode: "apikey",
            UrlVariable: new("key", "腾讯位置服务 Key", "Tencent Maps Key", "", "腾讯位置服务控制台 Key"), NameZh: "腾讯地图",
            TokenUrl: "https://lbs.qq.com/dev/console/application/mine"),

        // Life (1)
        new("luckin", "Luckin Coffee", "life", "查询附近门店、浏览菜单、预览并创建瑞幸订单；在瑞幸 AI 开放平台复制 Token", "Find nearby stores, browse drinks, preview and create Luckin Coffee orders; copy a token from the Luckin AI platform", "#0022ab", "LK", "Coffee",
            McpUrl: "https://gwmcp.lkcoffee.com/order/user/mcp", Transport: "http", AuthMode: "bearer", NameZh: "瑞幸咖啡",
            TokenUrl: "https://open.lkcoffee.com/mcp",
            AgentInstructions: """
                - Luckin MCP supports in-store self-pickup only. If the owner asks for delivery, explain that delivery is not supported and continue only after they accept self-pickup.
                - Use `queryShopList` before ordering; it requires latitude and longitude, so ask the owner for a location or store name when neither is known. Confirm stores by name and address rather than exposing coordinates.
                - Use `searchProductForMcp` to match drinks and `queryProductDetailInfo` before changing attributes; use `switchProduct` for size, temperature, sweetness, milk, beans, and other attributes. Follow the live tool schema when it differs from memory.
                - Always call `previewOrder` before `createOrder`; show the itemized price and discount, get explicit owner confirmation, and pass any non-empty `couponCodeList` from the preview verbatim into `createOrder`. Never create an order or payment request without that confirmation.
                - When product results contain `pictureUrl`, render each drink as a compact Markdown card with `![productName](pictureUrl)` and include the name, selected attributes, price, and tags. Do not paste raw JSON or tool names into the owner-facing reply.
                - After `createOrder`, render `payOrderQrCodeUrl` as a Markdown image such as `![微信支付二维码](payOrderQrCodeUrl)` when present, include the payable amount and order ID, and provide the payment link as a clickable fallback. Never truncate payment URLs or invent a QR code; until payment is confirmed, do not present pickup codes or pickup QR codes as valid.
                """),
    ];

    public static BotTemplateDefinition FindTemplate(string? id) =>
        Templates.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Templates[0];

    public static ConnectorAppDefinition? FindConnectorApp(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : ConnectorApps.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Expands any <c>{key}</c> placeholder in <see cref="ConnectorAppDefinition.McpUrl"/> using <paramref name="variableValue"/> or its default.</summary>
    public static string? ResolveMcpUrl(ConnectorAppDefinition app, string? variableValue = null)
    {
        if (string.IsNullOrWhiteSpace(app.McpUrl)) return null;
        if (app.UrlVariable is not { } v) return app.McpUrl;
        var val = string.IsNullOrWhiteSpace(variableValue) ? v.DefaultValue : variableValue.Trim();
        if (val.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            val = val[8..];
        }
        else if (val.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            val = val[7..];
        }
        val = val.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(val)) val = v.DefaultValue;
        if (string.IsNullOrWhiteSpace(val)) return null;
        return app.McpUrl.Replace("{" + v.Key + "}", val, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Normalizes a connector display name or app id into a safe MCP server identifier.</summary>
    public static string NormalizeMcpServerName(string? name, string fallback = "mcp")
    {
        if (string.IsNullOrWhiteSpace(name)) return fallback;
        var chars = name.Trim().ToLowerInvariant()
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-')
            .ToArray();
        var cleaned = new string(chars).Trim('-');
        while (cleaned.Contains("--", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("--", "-", StringComparison.Ordinal);
        }
        return cleaned.Length > 0 ? cleaned : fallback;
    }
}
