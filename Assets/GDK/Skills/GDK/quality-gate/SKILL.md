---
name: gdk-quality-gate
description: Validate project data, IDs, references, templates, feedback, audio and root prefab
inputs: GameKitProjectDefinition and project assets
outputs: ValidationReport.json
risk: low
---
# Quality Gate

از منوی `Ghomash/GDK/QA & Validation/Project/Validate Project` گزارش تعاملی و از منوی `Ghomash/GDK/QA & Validation/Project/Export Quality Gate Report` فایل JSON تولید کن.

خطاها باید قبل از تحویل Feature برطرف شوند. Warningها باید در گزارش Feature ثبت شوند. بررسی اصلی شامل Project Definition، Asset Catalog، Template Library، Audio، Feedback، Levelها و GameKitRoot Prefab است.
