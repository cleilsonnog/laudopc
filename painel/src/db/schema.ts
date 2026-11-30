import { relations } from "drizzle-orm";
import {
  boolean,
  index,
  integer,
  jsonb,
  pgEnum,
  pgTable,
  text,
  timestamp,
  uniqueIndex,
  uuid,
} from "drizzle-orm/pg-core";
import type { Laudo } from "@/lib/laudo-schema";

export const userRole = pgEnum("user_role", ["DONO", "TECNICO"]);
export const budgetPriority = pgEnum("budget_priority", ["URGENTE", "RECOMENDADO", "PLANO", "OPCIONAL"]);
// PROPOSTO: enviado ao cliente. REMOVIDO_LOJA: o técnico tirou na lixeira (cliente recusou no balcão).
// APROVADO / RECUSADO: resposta do cliente pela página do laudo (etapa 5).
export const budgetStatus = pgEnum("budget_status", ["PROPOSTO", "REMOVIDO_LOJA", "APROVADO", "RECUSADO"]);

const createdAt = () => timestamp("created_at", { withTimezone: true }).notNull().defaultNow();

// Loja (assistência técnica) que comprou a licença.
export const stores = pgTable("stores", {
  id: uuid("id").primaryKey().defaultRandom(),
  name: text("name").notNull(),
  city: text("city"),
  whatsapp: text("whatsapp"),
  // Texto curto que aparece no rodapé do laudo (endereço, horário, garantia...).
  footerNote: text("footer_note"),
  active: boolean("active").notNull().default(true),
  createdAt: createdAt(),
});

export const users = pgTable(
  "users",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    // Nulo só para a equipe LaudoPC (isAdmin).
    storeId: uuid("store_id").references(() => stores.id, { onDelete: "cascade" }),
    name: text("name").notNull(),
    email: text("email").notNull(),
    passwordHash: text("password_hash").notNull(),
    role: userRole("role").notNull().default("DONO"),
    isAdmin: boolean("is_admin").notNull().default(false),
    active: boolean("active").notNull().default(true),
    // Sobe ao trocar a senha: derruba as sessões antigas.
    sessionVersion: integer("session_version").notNull().default(1),
    createdAt: createdAt(),
  },
  (t) => [uniqueIndex("users_email_uq").on(t.email)],
);

// Chave que o programa usa para enviar laudos. Guardamos só o hash (SHA-256).
export const licenses = pgTable(
  "licenses",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    storeId: uuid("store_id")
      .notNull()
      .references(() => stores.id, { onDelete: "cascade" }),
    keyHash: text("key_hash").notNull(),
    // Últimos caracteres, para a loja reconhecer a chave na tela.
    keyHint: text("key_hint").notNull(),
    createdAt: createdAt(),
    revokedAt: timestamp("revoked_at", { withTimezone: true }),
    lastUsedAt: timestamp("last_used_at", { withTimezone: true }),
  },
  (t) => [uniqueIndex("licenses_key_hash_uq").on(t.keyHash), index("licenses_store_idx").on(t.storeId)],
);

export const reports = pgTable(
  "reports",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    storeId: uuid("store_id")
      .notNull()
      .references(() => stores.id, { onDelete: "cascade" }),
    // Código do link público (QR code). Aleatório, difícil de adivinhar.
    publicCode: text("public_code").notNull(),
    osNumber: text("os_number"),
    customerName: text("customer_name").notNull(),
    customerPhone: text("customer_phone"),
    computerName: text("computer_name"),
    criticalCount: integer("critical_count").notNull().default(0),
    attentionCount: integer("attention_count").notNull().default(0),
    data: jsonb("data").$type<Laudo>().notNull(),
    generatedAt: timestamp("generated_at", { withTimezone: true }).notNull(),
    expiresAt: timestamp("expires_at", { withTimezone: true }).notNull(),
    // Primeira vez que o cliente abriu o link.
    firstViewedAt: timestamp("first_viewed_at", { withTimezone: true }),
    createdAt: createdAt(),
  },
  (t) => [
    uniqueIndex("reports_public_code_uq").on(t.publicCode),
    index("reports_store_created_idx").on(t.storeId, t.createdAt.desc()),
  ],
);

export const budgetItems = pgTable(
  "budget_items",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    reportId: uuid("report_id")
      .notNull()
      .references(() => reports.id, { onDelete: "cascade" }),
    position: integer("position").notNull(),
    priority: budgetPriority("priority").notNull(),
    title: text("title").notNull(),
    reason: text("reason"),
    benefit: text("benefit"),
    priceCents: integer("price_cents").notNull().default(0),
    status: budgetStatus("status").notNull().default("PROPOSTO"),
    answeredAt: timestamp("answered_at", { withTimezone: true }),
  },
  (t) => [index("budget_items_report_idx").on(t.reportId, t.position)],
);

// Tabela de preços da loja. O programa baixa e usa para montar o orçamento.
// `code`: problema do diagnóstico que faz o programa sugerir o serviço (ver src/lib/servicos.ts).
export const services = pgTable(
  "services",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    storeId: uuid("store_id")
      .notNull()
      .references(() => stores.id, { onDelete: "cascade" }),
    code: text("code"),
    title: text("title").notNull(),
    benefit: text("benefit"),
    priceCents: integer("price_cents").notNull().default(0),
    createdAt: createdAt(),
  },
  (t) => [index("services_store_idx").on(t.storeId)],
);

// Tentativas de login, para frear quem tenta adivinhar senha.
export const loginAttempts = pgTable(
  "login_attempts",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    key: text("key").notNull(),
    createdAt: createdAt(),
  },
  (t) => [index("login_attempts_key_idx").on(t.key, t.createdAt)],
);

export const storesRelations = relations(stores, ({ many }) => ({
  users: many(users),
  licenses: many(licenses),
  reports: many(reports),
  services: many(services),
}));

export const servicesRelations = relations(services, ({ one }) => ({
  store: one(stores, { fields: [services.storeId], references: [stores.id] }),
}));

export const usersRelations = relations(users, ({ one }) => ({
  store: one(stores, { fields: [users.storeId], references: [stores.id] }),
}));

export const licensesRelations = relations(licenses, ({ one }) => ({
  store: one(stores, { fields: [licenses.storeId], references: [stores.id] }),
}));

export const reportsRelations = relations(reports, ({ one, many }) => ({
  store: one(stores, { fields: [reports.storeId], references: [stores.id] }),
  budgetItems: many(budgetItems),
}));

export const budgetItemsRelations = relations(budgetItems, ({ one }) => ({
  report: one(reports, { fields: [budgetItems.reportId], references: [reports.id] }),
}));

