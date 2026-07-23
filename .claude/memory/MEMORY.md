# Memory Index — MSG.BlazorApp

- [.NET Architecture Rules](dotnet-architecture.md) — layers, DI, ServiceResult, Identity, IDbContextFactory/Blazor concurrency, AsNoTracking list rule, OperationCanceledException, TestDbContextFactory
- [Frontend Styling Rules](frontend-styling.md) — MudBlazor 9.x layout, date picker standard (DatePickerHelper), forms, dialogs, tables, avatar, navigation
- [Data Privacy Rules](data-privacy.md) — user secrets, PersonalData, password policy, auth cookie, audit trail, HTTPS
- [Localization Rules](localization.md) — shared resource pattern, culture cookie, FluentValidation display names, resx key namespaces, per-user culture from DB
- [User Profile Feature](project_user_profile.md) — files, avatar storage, MudBlazor 9.x gotchas, IBrowserFile rule, DateOnly bridge
- [Audit Log Feature](project_audit_log.md) — entity-change history, AuditIgnore, IDbContextFactory pattern, resx keys, MudDateRangePicker null guard
- [Background Jobs Feature](project_background_jobs.md) — Hangfire infrastructure, IBackgroundJobService usage, dashboard at /jobs, recurring jobs pattern, UTC timezone gotcha, Serilog noise suppression
- [Email Service Feature](project_email_service.md) — Fluid/Liquid templates, SMTP/SendGrid providers, EmailSendJob, welcome email with reset-password token flow, Fluid 2.14.0 gotchas, SendGrid response check
- [Test After Every Feature](feedback_test_after_feature.md) — always add/update tests, build, and run tests before marking any task done
- [ItemCategories Feature](project_item_categories.md) — soft delete infrastructure, image file storage, MultimediaUpload component (EnableReorder gallery mode), FluentValidation async rules
- [Items Catalog Feature](project_items_catalog.md) — Currency/Item/ItemMultimedia entities, MediaUploadItem UI model, CoverImageUrl projection, unified create/edit form, EF query filter matching
- [LinkedIn Integration Feature](project_linkedin_integration.md) — Developer Portal setup (OpenID Connect + Share on LinkedIn products), redirect URI port gotcha, OAuth connection flow, publish-only architecture
- [Feature Module Removal Guide](feature_module_removal_guide.md) — how to fully strip or flag-disable an optional Features/&lt;Name&gt;/ module from this template, worked example using LinkedIn
