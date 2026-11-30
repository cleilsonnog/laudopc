import { z } from "zod";

export type FieldErrors = Record<string, string[]>;
export type FormState = { errors?: FieldErrors; message?: string; ok?: boolean } | undefined;

export function fieldErrors(error: z.ZodError): FieldErrors {
  const result: FieldErrors = {};
  for (const issue of error.issues) {
    const key = issue.path.join(".") || "_form";
    (result[key] ??= []).push(issue.message);
  }
  return result;
}

const optional = (max: number) =>
  z
    .string()
    .trim()
    .max(max, `Máximo de ${max} caracteres`)
    .transform((v) => v || null);

const email = z.string().trim().toLowerCase().pipe(z.email("E-mail inválido").max(160));

// Só dígitos, com DDD (10 ou 11); aceita +55 na frente.
const whatsapp = z
  .string()
  .transform((v) => v.replace(/\D/g, "").replace(/^55(?=\d{10,11}$)/, ""))
  .refine((v) => v === "" || /^\d{10,11}$/.test(v), "Use DDD + número")
  .transform((v) => v || null);

export const loginSchema = z.object({
  email,
  password: z.string().min(1, "Informe a senha").max(200),
});

export const storeSchema = z.object({
  name: z.string().trim().min(2, "Informe o nome da loja").max(80),
  city: optional(80),
  whatsapp,
  footerNote: optional(300),
});

export const newStoreSchema = storeSchema.extend({
  ownerName: z.string().trim().min(2, "Informe o nome do dono").max(80),
  ownerEmail: email,
});

export const passwordSchema = z
  .object({
    current: z.string().min(1, "Informe a senha atual"),
    next: z.string().min(10, "Use pelo menos 10 caracteres").max(200),
    confirm: z.string(),
  })
  .refine((v) => v.next === v.confirm, { path: ["confirm"], message: "As senhas não conferem" });

export const technicianSchema = z.object({
  name: z.string().trim().min(2, "Informe o nome").max(80),
  email,
});
