// Local orchestration for PrintX and PrintY (ADR 0009: Aspire locally, Compose on the beta VPS).
// Passwords are Aspire parameters: generated on first run and stored by Aspire outside the repo.
// Every resource has a named data volume, so local state survives AppHost restarts.
var builder = DistributedApplication.CreateBuilder(args);

// ADR 0003: one database per product, one schema per module inside it.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();

var printxDb = postgres.AddDatabase("printx-db", databaseName: "printx");
var printyDb = postgres.AddDatabase("printy-db", databaseName: "printy");

// ADR 0012: Wolverine over RabbitMQ between modules and between PrintX and PrintY.
// The product APIs carry their integration events over it (ADR 0016); the reference gives each one
// ConnectionStrings:rabbitmq with the generated password, so no credentials are committed.
var rabbitmq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin()
    .WithDataVolume();

// ADR 0004: single identity provider, realm `printverse` imported from deploy/keycloak on start.
// Keycloak skips the import when the realm already exists in the data volume (see README).
// Client secrets are never committed: the export holds placeholders that Keycloak resolves from
// PRINTY_AGENT_CLIENT_SECRET and PRINTX_WEB_CLIENT_SECRET, generated Aspire parameters stored outside the repo.
var printyAgentClientSecret = builder.AddParameter(
    "printy-agent-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// printx-web is a confidential client (ADR 0019): the Nuxt server signs in with this secret.
var printxWebClientSecret = builder.AddParameter(
    "printx-web-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// printx-accounts is the service account of PrintX.Api (ADR 0004, amended): it gives a user the creator realm role through the
// Keycloak admin API. Keycloak resolves PRINTX_ACCOUNTS_CLIENT_SECRET in the realm export; printx-api reads the same value as
// Keycloak__Admin__ClientSecret. Outside local runs it is an environment variable only.
var printxAccountsClientSecret = builder.AddParameter(
    "printx-accounts-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// Seals the BFF session and sign-in cookies (ADR 0019); the app refuses to start under 32 characters.
var printxWebSessionSecret = builder.AddParameter(
    "printx-web-session-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// Fixed host port so the token issuer URL stays stable across restarts.
// 18080, not 8080: 8080 is the default port of many local tools and services and often taken.
// The master admin password is a generated parameter too, so the permissions bootstrap below can sign in (user `admin`).
var keycloakAdminPassword = builder.AddParameter(
    "keycloak-admin-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

var keycloak = builder.AddKeycloak("keycloak", port: 18080, adminPassword: keycloakAdminPassword)
    .WithDataVolume()
    .WithRealmImport("../../deploy/keycloak")
    .WithEnvironment("PRINTY_AGENT_CLIENT_SECRET", printyAgentClientSecret)
    .WithEnvironment("PRINTX_WEB_CLIENT_SECRET", printxWebClientSecret)
    .WithEnvironment("PRINTX_ACCOUNTS_CLIENT_SECRET", printxAccountsClientSecret);

// Fine-grained admin permissions of printx-accounts (ADR 0025, option 7A): the realm import cannot carry them, so this one-shot
// container runs the idempotent script once Keycloak is up, and exits. It is the same script a deploy runs (deploy/README.md).
var keycloakBootstrap = builder.AddContainer("keycloak-bootstrap", "curlimages/curl", "8.11.1")
    .WithEntrypoint("/bin/sh")
    .WithBindMount("../../deploy/keycloak/bootstrap-accounts-permissions.sh", "/bootstrap.sh", isReadOnly: true)
    .WithArgs("/bootstrap.sh")
    .WithEnvironment("KEYCLOAK_URL", "http://keycloak:8080")
    .WithEnvironment("KEYCLOAK_ADMIN_PASSWORD", keycloakAdminPassword)
    .WaitFor(keycloak);

// PrintX API (#87): its own database, the broker (#178) and the Keycloak realm for token validation (ADR 0004).
var printxApi = builder.AddDotnetProject("printx-api", "../PrintX/PrintX.Api/PrintX.Api.csproj")
    .WithReference(printxDb)
    .WaitFor(printxDb)
    .WithReference(rabbitmq)
    .WaitFor(rabbitmq)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    // Turning the creator role on needs the permissions the bootstrap creates: start only after it has finished.
    .WaitForCompletion(keycloakBootstrap)
    .WithEnvironment("FileStorage__Local__RootPath", Path.GetFullPath(Path.Join(builder.AppHostDirectory, "..", "..", ".data", "printx-files")))
    .WithEnvironment("Keycloak__Admin__ClientSecret", printxAccountsClientSecret);

// Local file storage root of PrintY (ADR 0014): model files of print jobs. .data/ is git-ignored. The slicer worker reads
// these files, so when it joins the AppHost it must use the same root.
var printyFilesRoot = Path.GetFullPath(Path.Join(builder.AppHostDirectory, "..", "..", ".data", "printy-files"));

// PrintY API (#82): its own database, the broker (#178) and the Keycloak realm for token validation (ADR 0004).
// The keycloak reference gives it services:keycloak:http:0, from which it builds the realm URL.
// It applies its module migrations at startup, which only local runs and tests do (#136).
builder.AddDotnetProject("printy-api", "../PrintY/PrintY.Api/PrintY.Api.csproj")
    .WithReference(printyDb)
    .WaitFor(printyDb)
    .WithReference(rabbitmq)
    .WaitFor(rabbitmq)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WithEnvironment("Database__MigrateOnStartup", "true")
    .WithEnvironment("FileStorage__Local__RootPath", printyFilesRoot);

// PrintX web app (#91): Nuxt dev server with npm, also the BFF (ADR 0019). It must listen on 5173, the origin of the
// redirect URI of the printx-web client in the realm export (AppHost.UnitTests checks they match).
// isProxied: false lets Nuxt bind the port itself, which keeps Vite's HMR websocket direct.
// No automatic install: the app is an npm workspace member, so run `npm ci` once at the repo root.
builder.AddJavaScriptApp("printx-web", "../PrintX/PrintX.Web", "dev")
    .WithNpm(install: false)
    .WithHttpEndpoint(port: 5173, env: "PORT", isProxied: false)
    .WithEnvironment("NUXT_OIDC_ISSUER", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/printverse"))
    .WithEnvironment("NUXT_OIDC_CLIENT_SECRET", printxWebClientSecret)
    .WithEnvironment("NUXT_SESSION_SECRET", printxWebSessionSecret)
    // The BFF's /api proxy forwards the app's same-origin calls here (ADR 0019). The http endpoint, so Node
    // needs no development certificate.
    .WithEnvironment("NUXT_PRINTX_API_URL", printxApi.GetEndpoint("http"))
    .WaitFor(keycloak);

// Object storage (MinIO) is not added yet: the MinIO OSS images are no longer published.
// The replacement S3-compatible store is pending an owner decision on #7.
builder.Build().Run();
