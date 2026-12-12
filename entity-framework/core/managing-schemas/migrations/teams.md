---
title: Migrations in Team Environments - EF Core
description: Best practices for managing migrations and resolving conflicts in team environments with Entity Framework Core
author: SamMonoRT
ms.date: 12/10/2026
uid: core/managing-schemas/migrations/teams
---
# Migrations in Team Environments

When working with Migrations in team environments, various problems can arise when migrations are added by multiple developers around the same time; note that migrations aren't simply SQL scripts but also include a snapshot of the model at the time of that migration.

For example, imagine developer A and B both create work branches at the same time, and generate a migration in their branches. If developer A merges their branch and then developer B does the same, the latest migration (developer B's) will have a context snapshot that does not include the changes from developer A's migration. This can cause various forms of corruption in later migrations.

As a result, it is highly recommended to coordinate in advance and to avoid working concurrently on migrations in multiple branches when possible.

Migrations form an ordered sequence. Each migration's designer metadata represents the model at that point in the sequence and is used when the migration is removed. Don't resolve parallel migrations by sorting or renaming their files: the later migration would still contain metadata that doesn't include the other branch's changes.

## Detecting diverged migration trees

> [!NOTE]
> This feature was added in EF Core 11.

Starting with EF Core 11, the model snapshot records the ID of the latest migration in the <xref:Microsoft.EntityFrameworkCore.Infrastructure.ModelSnapshot.LastMigrationId> property:

```csharp
[DbContext(typeof(BloggingContext))]
partial class BloggingContextModelSnapshot : ModelSnapshot
{
    // If you encounter a merge conflict in the line below, it means you need to
    // discard one of the migration branches and recreate its migrations on top of
    // the other branch. See https://aka.ms/efcore-docs-migrations-conflicts for more info.
    public override string LastMigrationId => "20261211030849_AddBlogCreatedTimestamp";
```

This means that if two developers each create a migration on separate branches, merging those branches will produce a source control conflict on this line of the model snapshot file, since both branches modify the latest migration ID. This conflict is an important signal: it tells you that the migration trees have diverged, and one of them must be discarded before proceeding.

To resolve this, follow the steps in [Resolving diverged migration trees](#resolving-diverged-migration-trees) below: abort the merge, remove your migration (keeping your model changes), merge your teammate's changes, and then re-add your migration.

EF Core 10 and earlier don't record the latest migration ID in the model snapshot, so a source control system may merge the snapshot without reporting this conflict. The migration trees are still diverged and must be resolved using the same workflow.

## Resolving diverged migration trees

If, when merging a branch, a diverged migration tree is detected, resolve it by re-creating your migration. Follow these steps:

1. Abort the merge and return to your working directory before the merge.
2. Remove your migration, but keep the model changes that produced it. Source control can be used to remove only the generated migration files and restore the pre-migration snapshot.
3. Merge your teammate's changes into your working directory.
4. Re-add your migration so it is based on the merged model snapshot.

After doing this, your migration is cleanly based on top of any migrations that have been added in the other branch, and its context snapshot contains all previous changes. Your migration can now be safely shared with the rest of the team.

Don't run `dotnet ef migrations remove` (or `Remove-Migration`) after parallel migrations have already been merged into an invalid sequence. The command restores the model represented by the preceding migration's designer metadata, which may not contain the other branch's changes. Use source control to return to a coherent pre-merge state, and then follow the steps above.

## Revert migration changes in source control

Reverting a source control commit doesn't change any database. Before removing migration code, choose one of these approaches:

* If the migration hasn't been applied to a shared database, remove the migration and then revert the model changes.
* If the migration has been applied, migrate the database to an earlier migration while the migration code is still available, or deploy a new corrective migration. Keep application and database deployment compatible throughout the rollback.

Don't remove migration source that is still recorded in a shared database. If the code was already reverted, check out or restore the commit containing the migration to generate and test the rollback, and then commit a coherent migration sequence.

## Review and gate migration scripts

Production deployments often require sign-off on schema changes. Instead of applying migrations directly, generate the SQL that EF Core would execute and run it through the same review process as other changes.

Generate the script for review in CI:

```dotnetcli
dotnet ef migrations script --idempotent -o artifacts/migrate.sql
```

Note that idempotent scripts depend on provider support. For example, SQLite doesn't currently support generating them; in that case generate a versioned script pair instead.

Use Azure DevOps [approvals and gates](/azure/devops/pipelines/process/approvals) (or the equivalent in your CI system) to hold the deployment until a reviewer signs off on the exact SQL:

```yaml
stages:
- stage: generate
  jobs:
  - job: build
    steps:
    - script: dotnet ef migrations script --idempotent -o $(Build.ArtifactStagingDirectory)/migrate.sql
      displayName: Generate migration script
    - script: dotnet ef migrations script PreviousMigration Latest -o $(Build.ArtifactStagingDirectory)/rollback.sql
      displayName: Generate rollback script
    - publish: $(Build.ArtifactStagingDirectory)
      artifact: sql

- stage: review
  jobs:
  - deployment: signoff
    environment: dba-review
    strategy:
      runOnce:
        deploy:
          steps:
          - download: current
            artifact: sql
          - script: echo "Review migrate.sql and rollback.sql in $(Pipeline.Workspace)/sql"

- stage: deploy
  jobs:
  - deployment: apply
    environment: production
    strategy:
      runOnce:
        deploy:
          steps:
          - download: current
            artifact: sql
          - script: sqlcmd -i "$(Pipeline.Workspace)/sql/migrate.sql"
            displayName: Apply the approved script
```

Deploy the reviewed script itself rather than regenerating SQL at deploy time, so reviewers approve the exact operations that run.

### Rollback scripts

In `dotnet ef migrations script`, `from` describes the initial database state and `to` the target state; a `from` newer than `to` emits the migrations' `Down` operations instead. Generate a rollback script from the current (newer) migration state back to an earlier target and store it next to the forward script.

> [!WARNING]
> A rollback script runs the migrations' `Down` operations, but it can't generally reconstruct data that the forward migration dropped or transformed. Test the rollback against a copy of the production schema and review the data impact before relying on it.
