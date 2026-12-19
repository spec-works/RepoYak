using System.Collections.Concurrent;
using System.Text.Json;
using A2A;
using SpecWorks.AiCatalog.Models;
using SpecWorks.AiCatalog.Validation;
using CatalogDocument = SpecWorks.AiCatalog.Models.AiCatalog;

namespace RepoYak.Api;

public sealed class AgentRegistry : IHostedService, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, HostedAgent> _agents = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _changes = new(1, 1);
    private readonly string? _initialWorkspace;
    private readonly string _stateDirectory;
    private readonly string[] _allowedRoots;
    private readonly string _baseUrl;
    private readonly Func<AgentRegistration, RepositoryKnowledge, IHostedAgentRuntime> _factory;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<AgentRegistry> _logger;
    private FileStream? _registryLock;
    private string _hostId = "";
    private readonly string _statePath;
    private readonly int? _port;
    private volatile Dictionary<string, string[]> _catalogs = new(StringComparer.Ordinal);
    private bool _stopped;
    private readonly bool? _persistentTasksOverride;
    private readonly string? _sessionModeOverride;
    private bool _persistentTasks = true;
    private string _defaultSessionMode = "single";
    private HistoryQueryPolicy _historyPolicy = new(TimeZoneInfo.Local.Id);
    private readonly TaskHistoryHealth _historyHealth = new();
    private string HistoryPath => Path.Combine(_stateDirectory, "history.db");

    public AgentRegistry(string? initialWorkspace, string stateDirectory, IEnumerable<string> allowedRoots,
        string baseUrl, Func<AgentRegistration, RepositoryKnowledge, IHostedAgentRuntime> factory,
        ILoggerFactory loggerFactory, string? configPath = null, int? port = null,
        bool? persistentTasks = null, string? defaultSessionMode = null)
    {
        _initialWorkspace = initialWorkspace is null ? null : NormalizePath(initialWorkspace);
        _stateDirectory = Path.GetFullPath(stateDirectory);
        _allowedRoots = allowedRoots.Select(NormalizePath).ToArray();
        _baseUrl = baseUrl.TrimEnd('/');
        _factory = factory;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<AgentRegistry>();
        _statePath = configPath is null ? Path.Combine(_stateDirectory, "agents.json") : Path.GetFullPath(configPath);
        _port = port;
        _persistentTasksOverride = persistentTasks;
        _sessionModeOverride = defaultSessionMode is null ? null : SessionModes.Validate(defaultSessionMode);
    }

    private string StatePath => _statePath;
    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_stateDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        _registryLock = new FileStream(StatePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            var existingState = File.Exists(StatePath);
            var state = existingState
                ? JsonSerializer.Deserialize<HostConfiguration>(
                    await File.ReadAllTextAsync(StatePath, cancellationToken), JsonOptions)
                    ?? throw new InvalidOperationException("Agent registry state is null.")
                : new HostConfiguration(Guid.NewGuid().ToString("N"), []);
            if (!Guid.TryParseExact(state.HostId, "N", out _) || state.Agents is null)
            {
                throw new InvalidOperationException("Agent registry state is invalid.");
            }
            _hostId = state.HostId;
            _persistentTasks = _persistentTasksOverride ?? state.PersistentTasks;
            _defaultSessionMode = SessionModes.Validate(_sessionModeOverride ?? state.DefaultSessionMode);
            _historyPolicy = new HistoryQueryPolicy(state.HistoryTimeZone ?? TimeZoneInfo.Local.Id,
                state.HistoryWorkdayCutoff);
            if (_persistentTasks)
            {
                await SqliteTaskStore.InitializeAsync(HistoryPath, cancellationToken);
            }
            _catalogs = state.Catalogs ?? new Dictionary<string, string[]>
            {
                ["default"] = state.Agents.Select(a => a.Id).ToArray()
            };
            foreach (var (name, members) in _catalogs)
            {
                AgentIds.Validate(name);
                if (members is null || members.Distinct().Count() != members.Length
                    || members.Any(id => !state.Agents.Any(a => a.Id == id)))
                {
                    throw new InvalidOperationException("Catalog memberships are invalid.");
                }
            }
            if (!_catalogs.ContainsKey("default"))
            {
                _catalogs = new Dictionary<string, string[]>(_catalogs) { ["default"] = [] };
            }
            foreach (var registration in state.Agents)
            {
                AgentIds.Validate(registration.Id);
                if (registration.Persona is not null)
                {
                    PersonaNames.Validate(registration.Persona);
                }
                if (registration.SessionMode is not null)
                {
                    SessionModes.Validate(registration.SessionMode);
                }
                if (_agents.ContainsKey(registration.Id) || _agents.Values.Any(
                    a => a.Registration.WorkspacePath.Equals(NormalizePath(registration.WorkspacePath), PathComparison)))
                {
                    throw new InvalidOperationException("Agent registry contains duplicate IDs or repository paths.");
                }
                var normalized = registration with { WorkspacePath = NormalizePath(registration.WorkspacePath) };
                _agents[registration.Id] = await StartAgentAsync(normalized, cancellationToken);
            }
            if (!existingState)
            {
                if (_initialWorkspace is not null)
                {
                    await AddAsync(new RegisterAgentRequest(_initialWorkspace), cancellationToken);
                }
                else
                {
                    await SaveAsync([], cancellationToken);
                }
            }
            else if (state.Catalogs is null || !state.Catalogs.ContainsKey("default")
                || (_port is not null && state.Port != _port)
                || state.PersistentTasks != _persistentTasks || state.DefaultSessionMode != _defaultSessionMode
                || state.HistoryTimeZone is null)
            {
                await SaveAsync(_agents.Values.Select(a => a.Registration), cancellationToken);
            }
        }
        catch
        {
            await StopAsync(CancellationToken.None);
            throw;
        }
    }

    public IReadOnlyList<AgentRegistrationView> List(string? catalog = null)
    {
        var members = catalog is null ? null : RequireCatalog(catalog);
        return _agents.Values.Where(a => members is null || members.Contains(a.Registration.Id))
            .OrderBy(a => a.Registration.Id, StringComparer.Ordinal).Select(agent => View(agent)).ToArray();
    }

    private AgentRegistrationView View(HostedAgent agent, string? baseUrl = null) => new(
        agent.Registration.Id, agent.Registration.WorkspacePath, agent.Status, agent.Error,
        $"{(baseUrl ?? _baseUrl).TrimEnd('/')}/agents/{agent.Registration.Id}/.well-known/agent-card.json", agent.Registration.Persona,
        _catalogs.Where(c => c.Value.Contains(agent.Registration.Id)).Select(c => c.Key).Order().ToArray(),
        agent.Registration.SessionMode ?? _defaultSessionMode,
        _persistentTasks ? agent.Registration.SessionMode ?? _defaultSessionMode : "single");

    public AgentCard GetCard(string id, string? baseUrl = null)
    {
        var card = RequireReady(id).Card ?? throw new InvalidOperationException("Ready agent has no card.");
        return baseUrl is null ? card : AgentCards.WithBaseUrl(card, baseUrl, id);
    }

    public IA2ARequestHandler GetHandler(string id) => RequireReady(id).Server
        ?? throw new InvalidOperationException("Ready agent has no A2A server.");

    private HostedAgent RequireReady(string id)
    {
        if (_historyHealth.Failed)
        {
            throw new AgentRegistryException(503, "Task history is unavailable. Repair storage and restart the host.");
        }
        if (!_agents.TryGetValue(id, out var agent))
        {
            throw new AgentRegistryException(404, $"Agent '{id}' is not registered.");
        }
        if (agent.Status != "ready")
        {
            throw new AgentRegistryException(503, $"Agent '{id}' is not ready. Inspect the management endpoint for details.");
        }
        return agent;
    }

    private string[] RequireCatalog(string name)
    {
        AgentIds.Validate(name);
        return _catalogs.TryGetValue(name, out var members) ? members
            : throw new AgentRegistryException(404, $"Catalog '{name}' does not exist.");
    }

    public CatalogDocument Catalog(string name = "default", string? baseUrl = null)
    {
        var members = RequireCatalog(name);
        var catalog = new CatalogDocument
        {
            SpecVersion = "1.0",
            Host = new HostInfo { Identifier = $"urn:agentdock:host:{_hostId}", DisplayName = "RepoYak" },
            Entries = _agents.Values.Where(a => a.Status == "ready" && members.Contains(a.Registration.Id))
                .OrderBy(a => a.Registration.Id).Select(a => new CatalogEntry
                {
                    Identifier = $"urn:air:{_hostId}.localhost:{a.Registration.Id}",
                    DisplayName = a.Card!.Name,
                    Description = a.Card.Description,
                    Type = "application/a2a-agent-card+json",
                    Tags = [a.Registration.Id, "agent", "knowledge", "skills", "tools"],
                    Url = View(a, baseUrl).CardUrl
                }).ToList()
        };
        if (!AiCatalogValidator.Validate(catalog, ConformanceLevel.Discoverable).IsValid)
        {
            throw new AgentRegistryException(500, "Generated AI Catalog failed structural validation.");
        }
        return catalog;
    }

    public async Task<AgentRegistrationView> AddAsync(RegisterAgentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.WorkspacePath))
        {
            throw new AgentRegistryException(400, "A repository path is required.");
        }
        var path = NormalizePath(request.WorkspacePath);
        var id = request.Id is null ? AgentIds.FromWorkspace(path, request.Persona) : AgentIds.Validate(request.Id);
        var catalog = AgentIds.Validate(request.Catalog ?? "default");
        if (request.Persona is not null)
        {
            PersonaNames.Validate(request.Persona);
        }
        if (request.SessionMode is not null)
        {
            SessionModes.Validate(request.SessionMode);
        }
        ValidateWorkspace(path);
        // Validate workspace descriptions before reserving or persisting a registration.
        var knowledge = new RepositoryKnowledge(path);
        _ = knowledge.Identity;
        await _changes.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_stopped, this);
            if (_agents.TryGetValue(id, out var existing))
            {
                if (request.Catalog is not null && existing.Registration.WorkspacePath.Equals(path, PathComparison)
                    && (request.Persona is null || request.Persona == existing.Registration.Persona)
                    && (request.SessionMode is null
                        || request.SessionMode == (existing.Registration.SessionMode ?? _defaultSessionMode)))
                {
                    var memberships = WithMembership(catalog, id);
                    await SaveAsync(_agents.Values.Select(a => a.Registration), cancellationToken, memberships);
                    _catalogs = memberships;
                    return View(existing);
                }
                throw new AgentRegistryException(409, $"Agent ID '{id}' is already registered. Supply a different ID.");
            }
            if (_agents.Values.Any(a => a.Registration.WorkspacePath.Equals(path, PathComparison)))
            {
                throw new AgentRegistryException(409, "This repository folder is already registered.");
            }
            var registration = new AgentRegistration(id, path, request.Persona, request.SessionMode,
                IdWasExplicit: request.Id is not null);
            var agent = await StartAgentAsync(registration, cancellationToken);
            var catalogs = WithMembership(catalog, id);
            try
            {
                await SaveAsync(_agents.Values.Select(a => a.Registration).Append(registration), cancellationToken, catalogs);
            }
            catch
            {
                await agent.DisposeRuntimeAsync();
                throw;
            }
            _agents[id] = agent;
            _catalogs = catalogs;
            return View(agent);
        }
        finally
        {
            _changes.Release();
        }
    }

    private Dictionary<string, string[]> WithMembership(string catalog, string id) =>
        new(_catalogs, StringComparer.Ordinal)
        {
            [catalog] = (_catalogs.GetValueOrDefault(catalog) ?? []).Append(id).Distinct().Order().ToArray()
        };

    public async Task RemoveAsync(string id, CancellationToken cancellationToken, string? catalog = null)
    {
        await _changes.WaitAsync(cancellationToken);
        try
        {
            if (!_agents.TryGetValue(id, out var agent))
            {
                throw new AgentRegistryException(404, $"Agent '{id}' is not registered.");
            }
            if (catalog is not null)
            {
                var members = RequireCatalog(catalog);
                if (!members.Contains(id))
                {
                    throw new AgentRegistryException(404, $"Agent '{id}' is not in catalog '{catalog}'.");
                }
                var catalogs = new Dictionary<string, string[]>(_catalogs)
                {
                    [catalog] = members.Where(member => member != id).ToArray()
                };
                await SaveAsync(_agents.Values.Select(a => a.Registration), cancellationToken, catalogs);
                _catalogs = catalogs;
                return;
            }
            agent.Status = "stopping";
            try
            {
                await agent.DisposeRuntimeAsync();
                var catalogs = _catalogs.ToDictionary(c => c.Key, c => c.Value.Where(member => member != id).ToArray());
                await SaveAsync(_agents.Values.Where(a => a != agent).Select(a => a.Registration), CancellationToken.None, catalogs);
                _agents.TryRemove(id, out _);
                _catalogs = catalogs;
            }
            catch (Exception exception)
            {
                agent.Status = "failed";
                agent.Error = exception.Message;
                _logger.LogError(exception, "Failed to unregister agent {AgentId}", id);
                throw;
            }
        }
        finally
        {
            _changes.Release();
        }
    }

    private async Task<HostedAgent> StartAgentAsync(AgentRegistration registration, CancellationToken cancellationToken)
    {
        var agent = new HostedAgent(registration);
        IHostedAgentRuntime? runtime = null;
        try
        {
            if (_historyHealth.Failed)
            {
                throw new InvalidOperationException("Task history is unavailable.");
            }
            ValidateWorkspace(registration.WorkspacePath);
            ITaskStore store = new InMemoryTaskStore();
            if (_persistentTasks)
            {
                var owner = SqliteTaskStore.OwnerKey(_hostId, registration.Id, registration.WorkspacePath);
                try
                {
                    await SqliteTaskStore.RegisterOwnerAsync(HistoryPath, owner, _hostId, registration, cancellationToken);
                }
                catch (Exception exception) when (exception is Microsoft.Data.Sqlite.SqliteException or IOException)
                {
                    _historyHealth.Fail();
                    throw;
                }
                store = new SqliteTaskStore(HistoryPath, owner, _historyHealth);
            }
            if (!_persistentTasks && (registration.SessionMode ?? _defaultSessionMode) == "daily")
            {
                _logger.LogWarning("Agent {AgentId} requests daily sessions without persistent history; effective mode remains single.",
                    registration.Id);
            }
            var knowledge = new RepositoryKnowledge(registration.WorkspacePath);
            var identity = knowledge.Identity;
            if (registration.IdWasExplicit)
            {
                identity = identity with { Name = registration.Id };
            }
            else if (registration.Persona is { } persona)
            {
                identity = identity with { Name = $"{persona}({identity.Name})" };
            }
            var advertisedSkills = knowledge.AdvertisedSkills(registration.Id,
                warning => _logger.LogWarning("{AdvertisementWarning}", warning));
            var card = AgentCards.Create(_baseUrl, registration.Id, identity, advertisedSkills);
            runtime = _factory(registration, knowledge);
            if (runtime is CopilotAgentService copilot && store is SqliteTaskStore history)
            {
                copilot.AttachHistory(history, _historyPolicy, registration.SessionMode ?? _defaultSessionMode);
            }
            await runtime.StartAsync(cancellationToken);
            agent.Runtime = runtime;
            agent.Card = card;
            agent.Server = new InputAwareA2AServer(new RepositoryAgentHandler(runtime,
                _loggerFactory.CreateLogger<RepositoryAgentHandler>(), recordRequests: _persistentTasks), store,
                new ChannelEventNotifier(), _loggerFactory.CreateLogger<A2AServer>(),
                new A2AServerOptions { SupportsStreaming = true });
            agent.Status = "ready";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }
            agent.Status = "failed";
            agent.Error = exception.Message;
            _logger.LogError(exception, "Failed to start agent {AgentId}", registration.Id);
        }
        catch
        {
            if (runtime is not null)
            {
                await runtime.DisposeAsync();
            }
            throw;
        }
        return agent;
    }

    private void ValidateWorkspace(string path)
    {
        if (_allowedRoots.Length != 0 && !_allowedRoots.Any(root => path.Equals(root, PathComparison)
            || path.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, PathComparison)))
        {
            throw new AgentRegistryException(403, "The repository folder is outside the configured allowed roots.");
        }
        for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        {
            if (directory.Exists && directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new AgentRegistryException(400, "Repository paths through symbolic links or junctions are not supported.");
            }
        }
    }

    private static string NormalizePath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            throw new AgentRegistryException(400, "Repository paths must be absolute.");
        }
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private async Task SaveAsync(IEnumerable<AgentRegistration> registrations, CancellationToken cancellationToken,
        Dictionary<string, string[]>? catalogs = null)
    {
        var state = new HostConfiguration(_hostId, registrations.OrderBy(a => a.Id).ToArray(), catalogs ?? _catalogs, _port,
            _persistentTasks, _defaultSessionMode, _historyPolicy.TimeZoneId, _historyPolicy.WorkdayCutoff);
        await File.WriteAllTextAsync(StatePath + ".tmp", JsonSerializer.Serialize(state, JsonOptions), cancellationToken);
        File.Move(StatePath + ".tmp", StatePath, overwrite: true);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _changes.WaitAsync(cancellationToken);
        try
        {
            if (_stopped)
            {
                return;
            }
            _stopped = true;
            var errors = new List<Exception>();
            foreach (var agent in _agents.Values)
            {
                agent.Status = "stopping";
                try
                {
                    await agent.DisposeRuntimeAsync();
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Failed to stop agent {AgentId}", agent.Registration.Id);
                    errors.Add(exception);
                }
            }
            _registryLock?.Dispose();
            _registryLock = null;
            if (errors.Count != 0)
            {
                throw new AggregateException("One or more agents failed to stop.", errors);
            }
        }
        finally
        {
            _changes.Release();
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync(CancellationToken.None);

    private sealed class HostedAgent(AgentRegistration registration)
    {
        public AgentRegistration Registration { get; } = registration;
        public string Status { get; set; } = "starting";
        public string? Error { get; set; }
        public AgentCard? Card { get; set; }
        public InputAwareA2AServer? Server { get; set; }
        public IHostedAgentRuntime? Runtime { get; set; }

        public async ValueTask DisposeRuntimeAsync()
        {
            try
            {
                if (Server is not null)
                {
                    await Server.DisposeAsync();
                }
            }
            finally
            {
                if (Runtime is not null)
                {
                    await Runtime.DisposeAsync();
                    Runtime = null;
                }
            }
        }
    }
}
