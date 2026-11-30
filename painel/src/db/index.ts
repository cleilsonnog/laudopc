import "server-only";
import { drizzle } from "drizzle-orm/node-postgres";
import { Pool } from "pg";
import * as schema from "./schema";

if (!process.env.DATABASE_URL) throw new Error("DATABASE_URL não definida");

// Neon (URL "pooled") ou Postgres local. Pool no escopo do módulo, reaproveitado entre requisições.
const pool = new Pool({
  connectionString: process.env.DATABASE_URL,
  max: 5,
  idleTimeoutMillis: 10_000,
  // A Neon em scale-to-zero leva alguns segundos para acordar.
  connectionTimeoutMillis: 30_000,
});
pool.on("error", (err) => console.error("Erro numa conexão ociosa do Postgres:", err));

export const db = drizzle({ client: pool, schema });
export type Db = typeof db;
