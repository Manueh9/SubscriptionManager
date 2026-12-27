// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Spec 16.4: "la URL va en una constante de configuración (SourceCodeUrl) que quien haga una
// versión derivada debe cambiar por la suya" — a fork changes this one line, not a build
// config or an env var, since the AGPL obligation it satisfies is about the *source itself*
// saying where to find it, nothing an environment could silently override.
export const SOURCE_CODE_URL = "https://github.com/Manueh9/SubscriptionManager";

export const LICENSE_LABEL = "AGPL-3.0-or-later";

// No automated versioning yet (CHANGELOG.es.md / the v0.2.0 tag are the source of truth) —
// this is kept in sync by hand until the project has a real release process.
export const APP_VERSION = "0.2.0";
