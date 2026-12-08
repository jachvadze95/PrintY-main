// Local orchestration for PrintX and PrintY (ADR 0009: Aspire locally, Compose on the beta VPS).
// Passwords are Aspire parameters: generated on first run and stored by Aspire outside the repo.
// Every resource has a named data volume, so local state survives AppHost restarts.
var builder = DistributedApplication.CreateBuilder(args);

// ADR 0003: one database per product, one schema per module inside it.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();

postgres.AddDatabase("printx-db", databaseName: "printx");
postgres.AddDatabase("printy-db", databaseName: "printy");

// ADR 0012: Wolverine over RabbitMQ between modules and between PrintX and PrintY.
builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin()
    .WithDataVolume();

// ADR 0004: single identity provider. Starts empty; the `printverse` realm import is #8.
// Fixed host port so the token issuer URL stays stable across restarts.
// 18080, not 8080: 8080 is the default port of many local tools and services and often taken.
builder.AddKeycloak("keycloak", port: 18080)
    .WithDataVolume();

// Object storage (MinIO) is not added yet: the MinIO OSS images are no longer published.
// The replacement S3-compatible store is pending an owner decision on #7.
builder.Build().Run();
