import { NextResponse, type NextRequest } from "next/server";
import { laudoSchema } from "@/lib/laudo-schema";
import { hit, isLimited, LIMITS } from "@/lib/rate-limit";
import { createReport, storeForLicenseKey } from "@/lib/reports";

// Recebe o laudo do programa. Autenticação: "Authorization: Bearer <chave de licença>".
// Contrato em docs/api-laudo.md.
const MAX_BYTES = 512 * 1024;

const error = (status: number, code: string, message: string, extra?: object) =>
  NextResponse.json({ error: code, message, ...extra }, { status });

export async function POST(request: NextRequest) {
  const auth = request.headers.get("authorization") ?? "";
  const key = auth.match(/^Bearer\s+(\S{10,80})$/i)?.[1];
  if (!key) return error(401, "unauthorized", "Chave de licença ausente.");

  const limitKey = `upload:${key.toUpperCase()}`;
  if (await isLimited(limitKey, LIMITS.upload)) {
    return error(429, "rate_limited", "Muitos envios em pouco tempo. Tente de novo mais tarde.");
  }
  await hit(limitKey);

  const license = await storeForLicenseKey(key);
  if (!license) return error(401, "invalid_license", "Chave de licença inválida ou revogada.");

  const length = Number(request.headers.get("content-length") ?? 0);
  if (length > MAX_BYTES) return error(413, "too_large", "Laudo grande demais.");
  const raw = await request.text();
  if (raw.length > MAX_BYTES) return error(413, "too_large", "Laudo grande demais.");

  let body: unknown;
  try {
    body = JSON.parse(raw);
  } catch {
    return error(400, "invalid_json", "O corpo não é um JSON válido.");
  }

  const parsed = laudoSchema.safeParse(body);
  if (!parsed.success) {
    const issues = parsed.error.issues.slice(0, 20).map((i) => ({ path: i.path.join("."), message: i.message }));
    return error(422, "invalid_laudo", "O laudo não segue o formato esperado.", { issues });
  }

  const report = await createReport(license.storeId, license.licenseId, parsed.data);
  return NextResponse.json(
    {
      id: report.id,
      code: report.publicCode,
      url: report.url,
      expiresAt: report.expiresAt.toISOString(),
      osNumber: report.osNumber,
    },
    { status: 201 },
  );
}
