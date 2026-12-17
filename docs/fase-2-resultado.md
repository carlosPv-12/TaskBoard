# Fase 2 · resultado del hito 2.1

La guía de prueba y los pasos de despliegue se completan al cerrar el hito.

## SQL de las migraciones
La API las aplica sola al arrancar. **Haz una copia de la base de datos antes de desplegar.**

### ApiTokens (bloque A): solo tablas nuevas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE TABLE [ApiTokens] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [Prefix] nvarchar(12) NOT NULL,
        [TokenHash] varbinary(32) NOT NULL,
        [Scopes] nvarchar(300) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [LastUsedAt] datetime2 NULL,
        [LastUsedIp] nvarchar(45) NULL,
        [RevokedAt] datetime2 NULL,
        CONSTRAINT [PK_ApiTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE TABLE [ApiAuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [ApiTokenId] int NOT NULL,
        [At] datetime2 NOT NULL,
        [Tool] nvarchar(80) NOT NULL,
        [Success] bit NOT NULL,
        [DurationMs] int NOT NULL,
        CONSTRAINT [PK_ApiAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiAuditLogs_ApiTokens_ApiTokenId] FOREIGN KEY ([ApiTokenId]) REFERENCES [ApiTokens] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiAuditLogs_ApiTokenId_At] ON [ApiAuditLogs] ([ApiTokenId], [At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiAuditLogs_At] ON [ApiAuditLogs] ([At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ApiTokens_TokenHash] ON [ApiTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiTokens_UserId] ON [ApiTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217121726_ApiTokens', N'10.0.12');
END;

COMMIT;
GO


```
