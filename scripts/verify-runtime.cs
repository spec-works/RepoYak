#:project ../src/RepoYak.Api/RepoYak.Api.csproj
#:property PublishAot=false

using Microsoft.Copilot;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using SpecWorks.AiCatalog.Parsing;
using SpecWorks.AiCatalog.Validation;
using A2A;
using RepoYak.Api;

if (args is not [var runtimePath, var stateDirectory, var hostPath])
{
    throw new ArgumentException("Provide the installed runtime path, disposable state directory, and host path.");
}

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
await using (var client = new CopilotClient(new CopilotClientOptions
{
    Mode = CopilotClientMode.Empty,
    GitHub = new() { UseLoggedInUser = false },
    Runtime = CreateRuntimeConnection(runtimePath, stateDirectory)
}))
{
    await client.StartAsync(timeout.Token);
    var response = await client.PingAsync("repoyak-package-check", timeout.Token);
    if (response.Message != "pong: repoyak-package-check")
    {
        throw new InvalidOperationException($"Unexpected runtime ping response: '{response.Message}', protocol {response.ProtocolVersion}.");
    }
    Console.WriteLine($"Packaged runtime SDK handshake succeeded (protocol {response.ProtocolVersion}).");
    var inputReceived = false;
    await using var inputSession = await client.CreateSessionAsync(new CreateSessionOptions
    {
        Tools = new() { AvailableTools = ["ask_user"] },
        Permissions = new() { OnRequest = PermissionHandler.ApproveAll },
        Interaction = new()
        {
            OnUserInputRequest = (request, _) =>
            {
                if (request.Question != "Choose a color." || request.Choices?.Contains("blue") != true)
                {
                    throw new InvalidOperationException("Unexpected packaged SDK user-input request.");
                }
                inputReceived = true;
                return Task.FromResult(new UserInputResponse { Answer = "blue", WasFreeform = false });
            }
        }
    }, timeout.Token);
#pragma warning disable MCPSDK001
    await inputSession.Rpc.Tools.ExecuteAsync("ask_user", JsonSerializer.SerializeToElement(new
    {
        question = "Choose a color.",
        choices = new[] { "red", "blue" },
        allowFreeform = false
    }), cancellationToken: timeout.Token);
#pragma warning restore MCPSDK001
    if (!inputReceived)
    {
        throw new InvalidOperationException("The packaged SDK did not invoke its user-input callback.");
    }
    Console.WriteLine("Packaged SDK user-input callback succeeded without inference.");
    var formReceived = false;
    await using var formSession = await client.CreateSessionAsync(new CreateSessionOptions
    {
        Tools = new() { AvailableTools = ["ask_user"] },
        Permissions = new() { OnRequest = PermissionHandler.ApproveAll },
        Interaction = new()
        {
            AskUserVariant = AskUserVariant.Elicitation,
            OnElicitationRequest = request =>
            {
                if (request.Message != "Choose a color." || request.RequestedSchema is null)
                {
                    throw new InvalidOperationException("Unexpected packaged SDK elicitation request.");
                }
                formReceived = true;
                return Task.FromResult(new ElicitationResult
                {
#pragma warning disable MCPSDK001
                    Action = Microsoft.Copilot.Rpc.UIElicitationResponseAction.Accept,
#pragma warning restore MCPSDK001
                    Content = new Dictionary<string, object> { ["color"] = "blue" }
                });
            }
        }
    }, timeout.Token);
#pragma warning disable MCPSDK001
    await formSession.Rpc.Tools.ExecuteAsync("ask_user", JsonSerializer.SerializeToElement(new
    {
        message = "Choose a color.",
        requestedSchema = new
        {
            type = "object",
            properties = new { color = new { type = "string" } },
            required = new[] { "color" }
        }
    }), cancellationToken: timeout.Token);
#pragma warning restore MCPSDK001
    if (!formReceived)
    {
        throw new InvalidOperationException("The packaged SDK did not invoke its elicitation callback.");
    }
    Console.WriteLine("Packaged SDK elicitation callback succeeded without inference.");

    var historyPath = Path.Combine(stateDirectory, "recall-check.db");
    await SqliteTaskStore.InitializeAsync(historyPath, timeout.Token);
    await SqliteTaskStore.RegisterOwnerAsync(historyPath, "recall-check", "native-host",
        new AgentRegistration("recall-check", stateDirectory), timeout.Token);
    var history = new SqliteTaskStore(historyPath, "recall-check");
    var historyTools = new SessionHistoryTools(history, new HistoryQueryPolicy("UTC")).Create();
    await using var historySession = await client.CreateSessionAsync(new CreateSessionOptions
    {
        Tools = new() { Definitions = [.. historyTools], AvailableTools = historyTools.Select(tool => tool.Name).ToList() },
        Permissions = new() { OnRequest = PermissionHandler.ApproveAll },
#pragma warning disable MCPSDK001
        Extensions = new() { Enabled = false }
#pragma warning restore MCPSDK001
    }, timeout.Token);
    var physical = await history.PrepareSessionAsync(historySession.SessionId, "native-tool-check", timeout.Token);
    await history.ActivateSessionAsync(physical.Key, timeout.Token);
    var archived = new AgentTask
    {
        Id = "native-task", ContextId = "synthetic",
        Status = new A2A.TaskStatus { State = TaskState.Completed, Timestamp = DateTimeOffset.UtcNow },
        History = [new Message { MessageId = "native-message", Role = Role.User,
            Parts = [Part.FromText("native-public-evidence")] }]
    };
    await history.SaveTaskAsync(archived.Id, archived, timeout.Token);
    await history.BindTaskSessionAsync(archived.Id, physical.Key, timeout.Token);
    var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
    var memoryInterval = new HistoryQueryPolicy("UTC").Resolve(today, today, "workday");
    var memoryEvidence = await history.ReadDailyEvidenceAsync(memoryInterval, token: timeout.Token);
    await history.SaveDailyMemoryAsync(today, memoryEvidence,
        [new MemoryFact("decision", "Native daily memory", [memoryEvidence.Sources[0].Reference])],
        true, DateTimeOffset.UtcNow, timeout.Token);
    foreach (var (name, arguments, evidence) in new (string, object, string)[]
    {
        ("search_history", new { fromDate = today, toDate = today, text = "native-public-evidence" }, "native-task"),
        ("list_history_sessions", new { fromDate = today, toDate = today }, physical.Key),
        ("read_history", new { reference = "native-task", kind = "task" }, "native-public-evidence"),
        ("history_statistics", new { fromDate = today, toDate = today }, "createdTasks"),
        ("recall_daily_memories", new { fromDate = today, toDate = today }, "Native daily memory")
    })
    {
#pragma warning disable MCPSDK001
        var result = await historySession.Rpc.Tools.ExecuteAsync(name, JsonSerializer.SerializeToElement(arguments),
            cancellationToken: timeout.Token);
#pragma warning restore MCPSDK001
        if (!JsonSerializer.Serialize(result).Contains(evidence, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Packaged SDK history tool {name} did not return expected evidence.");
    }
    Console.WriteLine("All five owner-scoped history/memory tools executed through the packaged SDK without inference.");
}

var extensionProfile = Path.Combine(stateDirectory, "extension-profile");
Directory.CreateDirectory(extensionProfile);
await File.WriteAllTextAsync(Path.Combine(extensionProfile, "settings.json"), """{"experimental":true}""");
await File.WriteAllTextAsync(Path.Combine(extensionProfile, "config.json"), "{}");
await using (var extensionClient = new CopilotClient(new CopilotClientOptions
{
    Mode = CopilotClientMode.Empty,
    GitHub = new() { UseLoggedInUser = false },
    Runtime = CreateRuntimeConnection(runtimePath, extensionProfile)
}))
{
    await extensionClient.StartAsync(timeout.Token);
    CreateSessionOptions ConfigureExtensions(bool requested) => new()
    {
        Tools = new() { AvailableTools = [] },
        Permissions = new() { OnRequest = PermissionHandler.ApproveAll },
        WorkingDirectory = extensionProfile,
        EnableConfigDiscovery = false,
        Experiments = new() { EnableExperimentalMode = true },
#pragma warning disable MCPSDK001
        Extensions = new() { Enabled = requested }
#pragma warning restore MCPSDK001
    };
    var rejectedExtensions = false;
    try
    {
        await using var unsupported = await extensionClient.CreateSessionAsync(ConfigureExtensions(true), timeout.Token);
    }
    catch (Exception exception) when (exception.ToString().Contains(
        "sdkPath is required when standalone extensions are requested", StringComparison.Ordinal))
    {
        rejectedExtensions = true;
    }
    if (!rejectedExtensions)
        throw new InvalidOperationException("The standalone-extension regression scenario was not reproduced.");
    await using var supported = await extensionClient.CreateSessionAsync(ConfigureExtensions(false), timeout.Token);
    Console.WriteLine("Standalone extension initialization failure reproduced and avoided with extensions disabled, without inference.");
}

using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();

var start = new ProcessStartInfo(hostPath)
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true
};
start.Environment.Clear();
foreach (var name in new[] { "PATH", "SystemRoot", "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE", "LOCALAPPDATA" })
{
    if (Environment.GetEnvironmentVariable(name) is { } value)
    {
        start.Environment[name] = value;
    }
}
start.ArgumentList.Add("start");
var configPath = Path.Combine(stateDirectory, "host.json");
start.ArgumentList.Add("--config");
start.ArgumentList.Add(configPath);
start.ArgumentList.Add("--port");
start.ArgumentList.Add(port.ToString());
start.ArgumentList.Add("--default-session-mode");
start.ArgumentList.Add("daily");
start.Environment["REPOSITORY_AGENT_PORT"] = port.ToString();
start.Environment["REPOAGENT_STATE_DIRECTORY"] = Path.Combine(stateDirectory, "host");
var copilotHome = Path.Combine(stateDirectory, "copilot");
Directory.CreateDirectory(copilotHome);
await File.WriteAllTextAsync(Path.Combine(copilotHome, "settings.json"), """{"experimental":true}""");
await File.WriteAllTextAsync(Path.Combine(copilotHome, "config.json"), "{}");
start.Environment["COPILOT_HOME"] = copilotHome;
start.Environment["COPILOT_DISABLE_KEYTAR"] = "1";
using var host = Process.Start(start) ?? throw new InvalidOperationException("Could not start the installed host.");
var stdout = host.StandardOutput.ReadToEndAsync();
var stderr = host.StandardError.ReadToEndAsync();
try
{
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(1) };
    while (true)
    {
        timeout.Token.ThrowIfCancellationRequested();
        if (host.HasExited)
        {
            throw new InvalidOperationException($"Installed host exited ({host.ExitCode}): {await stdout}\n{await stderr}");
        }
        try
        {
            using var health = JsonDocument.Parse(await http.GetStringAsync("/healthz", timeout.Token));
            if (health.RootElement.GetProperty("status").GetString() != "ok")
            {
                throw new InvalidOperationException("Installed host reported an unhealthy status.");
            }
            break;
        }
        catch (HttpRequestException) when (!timeout.IsCancellationRequested)
        {
            await Task.Delay(200, timeout.Token);
        }
        catch (TaskCanceledException) when (!timeout.IsCancellationRequested)
        {
            await Task.Delay(200, timeout.Token);
        }
    }
    using var catalog = await http.GetAsync("/catalog", timeout.Token);
    catalog.EnsureSuccessStatusCode();
    if (catalog.Content.Headers.ContentType?.MediaType != "application/ai-catalog+json")
    {
        throw new InvalidOperationException("Installed host did not expose the AI Catalog media type.");
    }
    var catalogDocument = AiCatalogParser.Parse(await catalog.Content.ReadAsStringAsync(timeout.Token));
    if (catalogDocument.SpecVersion != "1.0"
        || !AiCatalogValidator.Validate(catalogDocument, ConformanceLevel.Discoverable).IsValid)
    {
        throw new InvalidOperationException("Installed host did not expose a structurally valid AI Catalog v1.0 document.");
    }
    Console.WriteLine("Installed RepoYak host health and catalog checks succeeded.");

    var workspace = Path.Combine(stateDirectory, "workspace with spaces");
    Directory.CreateDirectory(workspace);
    await File.WriteAllTextAsync(Path.Combine(workspace, "README.md"), "# Package check\n\nDisposable workspace.");
    var skillDirectory = Directory.CreateDirectory(Path.Combine(workspace, "skills", "package-report")).FullName;
    var skillPath = Path.Combine(skillDirectory, "SKILL.md");
    async Task WriteSkillAsync(string description) => await File.WriteAllTextAsync(skillPath,
        $"---\nname: package-report\ndescription: {description}\nmetadata:\n  repoyak.advertise: \"true\"\n  repoyak.tags: 'package, verification'\n---\n",
        timeout.Token);
    await WriteSkillAsync("Release advertisement before restart.");
    await RunCommandAsync("add", workspace, "--id", "package-check", "--session-mode", "single");
    await VerifyRegistrationAsync(present: true);
    var cardUrl = "/agents/package-check/.well-known/agent-card.json";
    using var initialCardResponse = await http.GetAsync(cardUrl, timeout.Token);
    initialCardResponse.EnsureSuccessStatusCode();
    var initialTag = initialCardResponse.Headers.ETag
        ?? throw new InvalidOperationException("Release card is missing ETag.");
    var initialCard = await initialCardResponse.Content.ReadFromJsonAsync<AgentCard>(A2AJsonUtilities.DefaultOptions, timeout.Token);
    if (initialCard?.Skills.Count != 2 || initialCard.Skills[0].Id != "agentic-workspace"
        || initialCard.Skills[1].Id != "package-report"
        || initialCard.Skills[1].Description != "Release advertisement before restart.")
        throw new InvalidOperationException("Release card did not map the opted-in skill.");
    using (var head = await http.SendAsync(new(HttpMethod.Head, cardUrl), timeout.Token))
    {
        if (head.StatusCode != HttpStatusCode.OK || !initialTag.Equals(head.Headers.ETag)
            || (await head.Content.ReadAsByteArrayAsync(timeout.Token)).Length != 0
            || head.Headers.CacheControl?.MaxAge != TimeSpan.FromSeconds(60))
            throw new InvalidOperationException("Release HEAD card cache metadata was incorrect.");
    }
    using (var conditional = new HttpRequestMessage(HttpMethod.Get, cardUrl))
    {
        conditional.Headers.TryAddWithoutValidation("If-None-Match", "W/" + initialTag);
        using var response = await http.SendAsync(conditional, timeout.Token);
        if (response.StatusCode != HttpStatusCode.NotModified || !initialTag.Equals(response.Headers.ETag)
            || response.Headers.CacheControl?.MaxAge != TimeSpan.FromSeconds(60)
            || (await response.Content.ReadAsByteArrayAsync(timeout.Token)).Length != 0)
            throw new InvalidOperationException("Release conditional card response was incorrect.");
    }
    await WriteSkillAsync("Release advertisement after restart.");
    using (var snapshot = await http.GetAsync(cardUrl, timeout.Token))
    {
        if (!initialTag.Equals(snapshot.Headers.ETag))
            throw new InvalidOperationException("File edits unexpectedly changed the registered card snapshot.");
    }
    Console.WriteLine("Release advertised skill mapping, GET/HEAD, weak conditional GET and snapshot checks succeeded.");
    var hostConfig = JsonSerializer.Deserialize<HostConfiguration>(
        await File.ReadAllTextAsync(configPath, timeout.Token), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    if (!hostConfig.PersistentTasks || hostConfig.DefaultSessionMode != "daily"
        || hostConfig.Agents.Single().SessionMode != "single")
    {
        throw new InvalidOperationException("Installed host did not persist task/session policy settings.");
    }
    var historyPath = Path.Combine(configPath + ".state", "history.db");
    var history = new SqliteTaskStore(historyPath,
        SqliteTaskStore.OwnerKey(hostConfig.HostId, "package-check", workspace));
    var archivedTask = new AgentTask
    {
        Id = "native-history-check", ContextId = "history-check",
        Status = new A2A.TaskStatus { State = TaskState.Completed, Timestamp = DateTimeOffset.UtcNow },
        History = [new Message { MessageId = "history-message", Role = Role.User, Parts = [Part.FromText("Synthetic history check")] }],
        Artifacts = [new Artifact { ArtifactId = "history-result", Parts = [Part.FromText("Archived without inference")] }]
    };
    await history.SaveTaskAsync(archivedTask.Id, archivedTask, timeout.Token);
    var populatedCatalog = AiCatalogParser.Parse(await http.GetStringAsync("/catalog", timeout.Token));
    if (!AiCatalogValidator.Validate(populatedCatalog, ConformanceLevel.Discoverable).IsValid
        || populatedCatalog.Entries.Count != 1
        || populatedCatalog.Entries[0].Type != "application/a2a-agent-card+json")
    {
        throw new InvalidOperationException("Installed host did not advertise the registered agent in a valid AI Catalog.");
    }
    using (var sessionHttp = new HttpClient { BaseAddress = http.BaseAddress, Timeout = TimeSpan.FromSeconds(45) })
    {
        for (var rotation = 0; rotation < 2; rotation++)
        {
            using var sessionResponse = await sessionHttp.PostAsJsonAsync("/agents/package-check/message:send", new
            {
                message = new
                {
                    messageId = Guid.NewGuid().ToString("N"),
                    role = "ROLE_USER",
                    parts = new[] { new { text = "/new-session" } }
                }
            }, timeout.Token);
            var responseBody = await sessionResponse.Content.ReadAsStringAsync(timeout.Token);
            if (!sessionResponse.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Installed host session initialization failed ({sessionResponse.StatusCode}): {responseBody}");
            }
            using var reply = JsonDocument.Parse(responseBody);
            if (!reply.RootElement.TryGetProperty("message", out var message)
                || message.GetProperty("parts")[0].GetProperty("text").GetString()
                    != "Started a new agent session. Previous task records are unchanged.")
            {
                throw new InvalidOperationException($"Installed host returned an unexpected session initialization response: {responseBody}");
            }
        }
    }
    var physicalSessions = await history.ListSessionsAsync(cancellationToken: timeout.Token);
    if (physicalSessions.Count != 2 || physicalSessions[0].State != "closed"
        || physicalSessions[1].State != "active" || physicalSessions[1].PreviousKey != physicalSessions[0].Key)
        throw new InvalidOperationException("Installed host did not retain physical session rotation history.");
    Console.WriteLine("Installed host session initialization succeeded with experimental mode enabled, without inference.");
    await RunCommandAsync("stop");
    await host.WaitForExitAsync(timeout.Token);
    if (host.ExitCode != 0)
    {
        throw new InvalidOperationException($"Host shutdown failed ({host.ExitCode}): {await stderr}");
    }

    using var restarted = Process.Start(start) ?? throw new InvalidOperationException("Could not restart the installed host.");
    var restartedStdout = restarted.StandardOutput.ReadToEndAsync();
    var restartedStderr = restarted.StandardError.ReadToEndAsync();
    try
    {
        await VerifyRegistrationAsync(present: true);
        using (var refreshed = await http.GetAsync(cardUrl, timeout.Token))
        {
            var refreshedCard = await refreshed.Content.ReadFromJsonAsync<AgentCard>(A2AJsonUtilities.DefaultOptions, timeout.Token);
            if (initialTag.Equals(refreshed.Headers.ETag)
                || refreshedCard?.Skills[1].Description != "Release advertisement after restart.")
                throw new InvalidOperationException("Release restart did not refresh the skill and ETag.");
        }
        Console.WriteLine("Release restart refreshed advertised skills and ETag.");
        if ((await history.GetActiveSessionAsync(timeout.Token))?.Key != physicalSessions[1].Key)
            throw new InvalidOperationException("Installed host did not retain its ledger session selection after restart.");
        var taskClient = new A2AHttpJsonClient(new Uri(http.BaseAddress!, "/agents/package-check"), http);
        var retrievedTask = await taskClient.GetTaskAsync(new GetTaskRequest { Id = archivedTask.Id }, timeout.Token);
        if (retrievedTask.Status.State != TaskState.Completed
            || retrievedTask.Artifacts?[0].Parts[0].Text != "Archived without inference")
        {
            throw new InvalidOperationException("Installed host did not return the durable task after restart.");
        }
        using var views = JsonDocument.Parse(await RunCommandAsync("list"));
        if (views.RootElement[0].GetProperty("sessionMode").GetString() != "single"
            || views.RootElement[0].GetProperty("effectiveSessionMode").GetString() != "single")
        {
            throw new InvalidOperationException("Installed host reported an unexpected session policy.");
        }
        await RunCommandAsync("remove", "package-check");
        await VerifyRegistrationAsync(present: false);
        await RunCommandAsync("stop");
        await restarted.WaitForExitAsync(timeout.Token);
        if (restarted.ExitCode != 0)
        {
            throw new InvalidOperationException($"Restarted host shutdown failed ({restarted.ExitCode}): {await restartedStderr}");
        }
    }
    finally
    {
        if (!restarted.HasExited)
        {
            restarted.Kill(entireProcessTree: true);
        }
        await restarted.WaitForExitAsync();
        await Task.WhenAll(restartedStdout, restartedStderr);
    }
    Console.WriteLine("Installed CLI registration, persistence, removal, and graceful shutdown checks succeeded.");
}
finally
{
    if (!host.HasExited)
    {
        host.Kill(entireProcessTree: true);
    }
    await host.WaitForExitAsync();
    await Task.WhenAll(stdout, stderr);
    if (host.ExitCode != 0)
    {
        Console.Error.WriteLine(await stdout);
        Console.Error.WriteLine(await stderr);
    }
}

static RuntimeConnection CreateRuntimeConnection(string runtimePath, string baseDirectory)
{
    var runtime = RuntimeConnection.ForSpawnedStdio(path: runtimePath);
    runtime.BaseDirectory = baseDirectory;
    return runtime;
}

async Task<string> RunCommandAsync(params string[] arguments)
{
    var command = new ProcessStartInfo(hostPath)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    foreach (var argument in arguments)
    {
        command.ArgumentList.Add(argument);
    }
    command.ArgumentList.Add("--config");
    command.ArgumentList.Add(configPath);
    command.ArgumentList.Add("--port");
    command.ArgumentList.Add(port.ToString());
    using var process = Process.Start(command) ?? throw new InvalidOperationException("Could not run an installed CLI command.");
    var output = process.StandardOutput.ReadToEndAsync();
    var error = process.StandardError.ReadToEndAsync();
    try
    {
        await process.WaitForExitAsync(timeout.Token);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Installed CLI '{arguments[0]}' failed ({process.ExitCode}): {await error}");
        }
        return await output;
    }
    finally
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }
        await process.WaitForExitAsync();
        await Task.WhenAll(output, error);
    }
}

async Task VerifyRegistrationAsync(bool present)
{
    using var agents = JsonDocument.Parse(await RunCommandAsync("list"));
    var registrations = agents.RootElement.EnumerateArray().ToArray();
    if (registrations.Length != (present ? 1 : 0)
        || (present && (registrations[0].GetProperty("id").GetString() != "package-check"
            || registrations[0].GetProperty("status").GetString() != "ready")))
    {
        throw new InvalidOperationException("Installed CLI returned unexpected registrations.");
    }
}
