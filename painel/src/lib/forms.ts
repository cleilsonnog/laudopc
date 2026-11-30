// Converte FormData com nomes "a.b" e "lista.0.campo" em objeto aninhado.
// Campos de seleção múltipla com o mesmo nome viram array.
export function formToObject(formData: FormData): Record<string, unknown> {
  const result: Record<string, unknown> = {};

  for (const [key, raw] of formData.entries()) {
    if (key.startsWith("$ACTION")) continue;
    const value = typeof raw === "string" ? raw : "";
    const parts = key.split(".");
    let target: Record<string, unknown> = result;

    parts.forEach((part, i) => {
      const last = i === parts.length - 1;
      if (last) {
        const existing = target[part];
        if (existing === undefined) target[part] = value;
        else target[part] = Array.isArray(existing) ? [...existing, value] : [existing, value];
        return;
      }
      const nextIsIndex = /^\d+$/.test(parts[i + 1]);
      target[part] ??= nextIsIndex ? [] : {};
      target = target[part] as Record<string, unknown>;
    });
  }

  // Remove buracos de índices ("members.0", "members.3") deixados pela tela.
  const compact = (v: unknown): unknown => {
    if (Array.isArray(v)) return v.filter((x) => x !== undefined).map(compact);
    if (v && typeof v === "object") {
      return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, compact(x)]));
    }
    return v;
  };
  return compact(result) as Record<string, unknown>;
}

export function isUniqueViolation(error: unknown, constraint?: string): boolean {
  // Drizzle embrulha o erro do driver em `cause`.
  const e = (error as { cause?: unknown })?.cause ?? error;
  const pg = e as { code?: string; constraint?: string };
  return pg?.code === "23505" && (!constraint || pg.constraint === constraint);
}

export function isForeignKeyViolation(error: unknown): boolean {
  const e = (error as { cause?: unknown })?.cause ?? error;
  return (e as { code?: string })?.code === "23503";
}
