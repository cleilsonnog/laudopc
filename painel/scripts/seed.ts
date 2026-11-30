// Cria a conta da equipe LaudoPC (admin). Com SEED_DEMO=1 cria também uma loja de demonstração
// e mostra a chave de licença para usar em `npm run laudo:exemplo`.
import "dotenv/config";
import bcrypt from "bcryptjs";
import { eq } from "drizzle-orm";
import { drizzle } from "drizzle-orm/node-postgres";
import { Pool } from "pg";
import * as schema from "../src/db/schema";
import { newLicenseKey } from "../src/lib/keys";

const { ADMIN_NAME = "Administrador", ADMIN_EMAIL, ADMIN_PASSWORD, DATABASE_URL } = process.env;
if (!DATABASE_URL || !ADMIN_EMAIL || !ADMIN_PASSWORD) {
  console.error("Defina DATABASE_URL, ADMIN_EMAIL e ADMIN_PASSWORD no .env");
  process.exit(1);
}
if (ADMIN_PASSWORD.length < 10) {
  console.error("ADMIN_PASSWORD precisa de pelo menos 10 caracteres");
  process.exit(1);
}

const pool = new Pool({ connectionString: DATABASE_URL });
const db = drizzle({ client: pool, schema });
const { users, stores, licenses } = schema;

async function main() {
  const email = ADMIN_EMAIL!.trim().toLowerCase();
  const existing = await db.query.users.findFirst({ where: eq(users.email, email) });
  if (existing) console.log(`Admin ${email} já existe.`);
  else {
    await db.insert(users).values({
      name: ADMIN_NAME,
      email,
      passwordHash: await bcrypt.hash(ADMIN_PASSWORD!, 10),
      isAdmin: true,
      storeId: null,
    });
    console.log(`Admin ${email} criado.`);
  }

  if (process.env.SEED_DEMO === "1") {
    const demoEmail = "dono@demo.laudopc.local";
    if (await db.query.users.findFirst({ where: eq(users.email, demoEmail) })) {
      console.log("Loja de demonstração já existe.");
      return;
    }
    const license = newLicenseKey();
    await db.transaction(async (tx) => {
      const [store] = await tx
        .insert(stores)
        .values({
          name: "Info Center Demonstração",
          city: "São Paulo - SP",
          whatsapp: "11912345678",
          footerNote: "Rua Exemplo, 123 · Seg a Sex 9h às 18h · Garantia de 90 dias nos serviços.",
        })
        .returning({ id: stores.id });
      await tx.insert(users).values({
        storeId: store.id,
        name: "Dono Demonstração",
        email: demoEmail,
        passwordHash: await bcrypt.hash(ADMIN_PASSWORD!, 10),
        role: "DONO",
      });
      await tx.insert(licenses).values({ storeId: store.id, keyHash: license.hash, keyHint: license.hint });
    });
    console.log(`Loja de demonstração criada. Login: ${demoEmail} (mesma senha do admin).`);
    console.log(`LAUDOPC_KEY=${license.key}`);
  }
}

main()
  .catch((e) => {
    console.error(e);
    process.exitCode = 1;
  })
  .finally(() => pool.end());
