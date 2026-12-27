// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Spec 14 / Api.es.md "Notas generales": no auth, local-first, single Content-Type throughout.
// Base URL comes from VITE_API_BASE_URL, falling back to the backend's dev launch profile
// port (Properties/launchSettings.json) so `npm run dev` works with zero configuration.
const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5166/api";

// The two shapes the backend's SpanishProblemDetails / [ApiController] validation can send
// (Api.es.md "Notas generales") — a plain ProblemDetails, or a ValidationProblemDetails with
// a per-field `errors` dictionary (camelCase keys).
export interface ProblemDetailsBody {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly title: string | undefined;
  readonly detail: string | undefined;
  readonly errors: Record<string, string[]> | undefined;

  constructor(status: number, body: ProblemDetailsBody | undefined) {
    super(body?.detail ?? body?.title ?? `Error ${status}`);
    this.status = status;
    this.title = body?.title;
    this.detail = body?.detail;
    this.errors = body?.errors;
  }
}

async function parseProblemDetails(response: Response): Promise<ProblemDetailsBody | undefined> {
  const text = await response.text();
  if (!text) return undefined;
  try {
    return JSON.parse(text) as ProblemDetailsBody;
  } catch {
    return undefined;
  }
}

interface RequestOptions {
  method?: string;
  body?: unknown;
  /** multipart/form-data upload — takes precedence over `body`, and skips the JSON header. */
  form?: FormData;
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await fetch(`${BASE_URL}${path}`, {
    method: options.method ?? (options.form ? "POST" : options.body !== undefined ? "POST" : "GET"),
    headers: options.form ? undefined : { "Content-Type": "application/json" },
    body: options.form ?? (options.body !== undefined ? JSON.stringify(options.body) : undefined),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await parseProblemDetails(response));
  }

  if (response.status === 204 || response.headers.get("Content-Length") === "0") {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body?: unknown) => request<T>(path, { method: "POST", body }),
  postForm: <T>(path: string, form: FormData) => request<T>(path, { method: "POST", form }),
  put: <T>(path: string, body?: unknown) => request<T>(path, { method: "PUT", body }),
  delete: <T>(path: string) => request<T>(path, { method: "DELETE" }),
  /** Absolute URL for a downloadable/streamed endpoint (.ics, backup .json) — not fetched here. */
  url: (path: string) => `${BASE_URL}${path}`,
};
