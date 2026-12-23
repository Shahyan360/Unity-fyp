import "server-only";
import { randomUUID } from "node:crypto";
import { promises as fs } from "node:fs";
import path from "node:path";
import postgres from "postgres";

export interface UserRecord {
  id: string;
  email: string;
  name: string;
  password_hash: string;
  token_version: number;
  preferences: Record<string, unknown>;
  created_at: string;
}

export interface EventRecord {
  kind: "visit" | "conversation" | "discovery";
  world: string;
  item: string;
  created_at: string;
}

export interface Store {
  kind: "postgres" | "file";
  createUser(name: string, email: string, passwordHash: string): Promise<UserRecord | null>;
  userByEmail(email: string): Promise<UserRecord | null>;
  userById(id: string): Promise<UserRecord | null>;
  updateUser(id: string, fields: Partial<Pick<UserRecord, "name" | "password_hash" | "token_version" | "preferences">>): Promise<UserRecord | null>;
  deleteUser(id: string): Promise<void>;
  addEvent(userId: string, kind: EventRecord["kind"], world: string, item: string): Promise<void>;
  events(userId: string): Promise<EventRecord[]>;
}

export class StoreUnavailableError extends Error {}

const databaseUrl = () => process.env.DATABASE_URL || process.env.POSTGRES_URL || process.env.NEON_DATABASE_URL || "";

let cached: Store | null = null;

export function getStore(): Store {
  if (cached) return cached;
  const url = databaseUrl();
  if (url) {
    cached = postgresStore(url);
  } else if (process.env.VERCEL) {
    // Serverless file systems are ephemeral, so accounts would silently vanish.
    throw new StoreUnavailableError(
      "Accounts are not connected to a database yet. Add a Postgres database (for example Neon) to this Vercel project.",
    );
  } else {
    cached = fileStore(path.join(process.cwd(), ".data", "accounts.json"));
  }
  return cached;
}

function postgresStore(url: string): Store {
  const sql = postgres(url, { max: 3, idle_timeout: 20, prepare: false, ssl: /localhost|127\.0\.0\.1/.test(url) ? false : "require" });
  let ready: Promise<unknown> | null = null;
  const migrate = () =>
    (ready ??= sql.begin(async (tx) => {
      await tx`CREATE TABLE IF NOT EXISTS lumen_users (
        id text PRIMARY KEY, email text NOT NULL, name text NOT NULL, password_hash text NOT NULL,
        token_version integer NOT NULL DEFAULT 0, preferences jsonb NOT NULL DEFAULT '{}'::jsonb,
        created_at timestamptz NOT NULL DEFAULT now())`;
      await tx`CREATE UNIQUE INDEX IF NOT EXISTS lumen_users_email ON lumen_users (lower(email))`;
      await tx`CREATE TABLE IF NOT EXISTS lumen_events (
        id bigserial PRIMARY KEY, user_id text NOT NULL REFERENCES lumen_users(id) ON DELETE CASCADE,
        kind text NOT NULL, world text NOT NULL, item text NOT NULL DEFAULT '', created_at timestamptz NOT NULL DEFAULT now())`;
      await tx`CREATE INDEX IF NOT EXISTS lumen_events_user ON lumen_events (user_id)`;
    }).catch((error) => {
      ready = null;
      throw error;
    }));
  const row = (r: Record<string, unknown> | undefined): UserRecord | null =>
    r ? ({ ...r, created_at: new Date(r.created_at as string).toISOString() } as UserRecord) : null;
  return {
    kind: "postgres",
    async createUser(name, email, passwordHash) {
      await migrate();
      const rows = await sql`INSERT INTO lumen_users (id, email, name, password_hash)
        VALUES (${randomUUID()}, ${email}, ${name}, ${passwordHash}) ON CONFLICT DO NOTHING RETURNING *`;
      return row(rows[0]);
    },
    async userByEmail(email) {
      await migrate();
      return row((await sql`SELECT * FROM lumen_users WHERE lower(email) = lower(${email})`)[0]);
    },
    async userById(id) {
      await migrate();
      return row((await sql`SELECT * FROM lumen_users WHERE id = ${id}`)[0]);
    },
    async updateUser(id, fields) {
      await migrate();
      const current = await this.userById(id);
      if (!current) return null;
      const next = { ...current, ...fields };
      const rows = await sql`UPDATE lumen_users SET name = ${next.name}, password_hash = ${next.password_hash},
        token_version = ${next.token_version}, preferences = ${sql.json(next.preferences as never)} WHERE id = ${id} RETURNING *`;
      return row(rows[0]);
    },
    async deleteUser(id) {
      await migrate();
      await sql`DELETE FROM lumen_users WHERE id = ${id}`;
    },
    async addEvent(userId, kind, world, item) {
      await migrate();
      await sql`INSERT INTO lumen_events (user_id, kind, world, item) VALUES (${userId}, ${kind}, ${world}, ${item})`;
    },
    async events(userId) {
      await migrate();
      const rows = await sql`SELECT kind, world, item, created_at FROM lumen_events WHERE user_id = ${userId} ORDER BY created_at LIMIT 5000`;
      return rows.map((r) => ({ ...(r as unknown as EventRecord), created_at: new Date(r.created_at).toISOString() }));
    },
  };
}

interface FileData {
  users: UserRecord[];
  events: (EventRecord & { user_id: string })[];
}

function fileStore(file: string): Store {
  let queue: Promise<unknown> = Promise.resolve();
  const read = async (): Promise<FileData> => {
    try {
      return JSON.parse(await fs.readFile(file, "utf8")) as FileData;
    } catch {
      return { users: [], events: [] };
    }
  };
  const write = async (data: FileData) => {
    await fs.mkdir(path.dirname(file), { recursive: true });
    const temporary = `${file}.${process.pid}.tmp`;
    await fs.writeFile(temporary, JSON.stringify(data, null, 1));
    await fs.rename(temporary, file);
  };
  // Serialise read-modify-write cycles within this process.
  const mutate = <T,>(change: (data: FileData) => T): Promise<T> => {
    const run = queue.then(async () => {
      const data = await read();
      const result = change(data);
      await write(data);
      return result;
    });
    queue = run.catch(() => undefined);
    return run;
  };
  return {
    kind: "file",
    createUser: (name, email, passwordHash) =>
      mutate((data) => {
        if (data.users.some((u) => u.email.toLowerCase() === email.toLowerCase())) return null;
        const user: UserRecord = { id: randomUUID(), email, name, password_hash: passwordHash, token_version: 0, preferences: {}, created_at: new Date().toISOString() };
        data.users.push(user);
        return user;
      }),
    userByEmail: async (email) => (await read()).users.find((u) => u.email.toLowerCase() === email.toLowerCase()) ?? null,
    userById: async (id) => (await read()).users.find((u) => u.id === id) ?? null,
    updateUser: (id, fields) =>
      mutate((data) => {
        const user = data.users.find((u) => u.id === id);
        if (!user) return null;
        Object.assign(user, fields);
        return { ...user };
      }),
    deleteUser: (id) =>
      mutate((data) => {
        data.users = data.users.filter((u) => u.id !== id);
        data.events = data.events.filter((e) => e.user_id !== id);
      }),
    addEvent: (userId, kind, world, item) =>
      mutate((data) => {
        data.events.push({ user_id: userId, kind, world, item, created_at: new Date().toISOString() });
      }),
    events: async (userId) => (await read()).events.filter((e) => e.user_id === userId).map(({ kind, world, item, created_at }) => ({ kind, world, item, created_at })),
  };
}
