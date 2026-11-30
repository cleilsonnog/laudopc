// Postgres local para desenvolvimento (PGlite), com os dados guardados em ~/.laudopc/banco.
// Fica fora da pasta do projeto de propósito: o Next.js vigia a pasta e recarregaria a página
// a cada gravação do banco.
import { spawn } from "node:child_process";
import { mkdirSync } from "node:fs";
import { homedir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const dir = join(homedir(), ".laudopc", "banco");
mkdirSync(dir, { recursive: true });

const painel = join(dirname(fileURLToPath(import.meta.url)), "..");
const server = join(painel, "node_modules", "@electric-sql", "pglite-socket", "dist", "scripts", "server.js");

console.log(`Banco local em ${dir} (porta 54329). Para desligar: Ctrl+C.`);
const child = spawn(process.execPath, [server, `--db=${dir}`, "--port=54329", "--max-connections=10"], { stdio: "inherit" });
child.on("exit", (code) => process.exit(code ?? 0));
for (const sig of ["SIGINT", "SIGTERM"]) process.on(sig, () => child.kill(sig));
