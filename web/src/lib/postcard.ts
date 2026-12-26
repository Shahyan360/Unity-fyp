"use client";

/**
 * Composes a 4:5 postcard on the visitor's device from the current 3D view,
 * the guide's takeaway and the visitor's progress. Nothing is uploaded.
 */
export interface PostcardInput {
  image: string;
  kicker: string;
  title: string;
  accent: string;
  quote: string | null;
  guideName: string;
  guideRole: string;
  portrait: string;
  found: number;
  total: number;
  label: string;
  site: string;
}

const W = 1080;
const H = 1350;

function loadImage(src: string) {
  return new Promise<HTMLImageElement>((resolve, reject) => {
    const img = new Image();
    img.decoding = "async";
    img.onload = () => resolve(img);
    img.onerror = () => reject(new Error(`Couldn't load ${src.slice(0, 40)}`));
    img.src = src;
  });
}

function wrap(ctx: CanvasRenderingContext2D, text: string, maxWidth: number, maxLines: number) {
  const words = text.split(/\s+/);
  const lines: string[] = [];
  let line = "";
  for (const word of words) {
    const next = line ? `${line} ${word}` : word;
    if (ctx.measureText(next).width > maxWidth && line) {
      lines.push(line);
      line = word;
      if (lines.length === maxLines) break;
    } else line = next;
  }
  if (lines.length < maxLines && line) lines.push(line);
  if (lines.length === maxLines && words.join(" ").length > lines.join(" ").length) lines[maxLines - 1] = lines[maxLines - 1].replace(/\s*\S*$/, "…");
  return lines;
}

/** Font families as the page loaded them (next/font gives them generated names). */
function families() {
  const probe = document.createElement("span");
  probe.className = "display";
  document.body.appendChild(probe);
  const serif = getComputedStyle(probe).fontFamily || "Georgia, serif";
  probe.remove();
  const sans = getComputedStyle(document.body).fontFamily || "system-ui, sans-serif";
  return { serif, sans };
}

export async function makePostcard(input: PostcardInput): Promise<Blob> {
  const canvas = document.createElement("canvas");
  canvas.width = W;
  canvas.height = H;
  const ctx = canvas.getContext("2d")!;
  const { serif, sans } = families();
  await document.fonts?.ready;

  ctx.fillStyle = "#0b0c10";
  ctx.fillRect(0, 0, W, H);

  // Scene, cover-cropped into the top of the card.
  const photoH = 860;
  try {
    const img = await loadImage(input.image);
    const scale = Math.max(W / img.width, photoH / img.height);
    const sw = W / scale;
    const sh = photoH / scale;
    ctx.drawImage(img, (img.width - sw) / 2, (img.height - sh) / 2, sw, sh, 0, 0, W, photoH);
  } catch {
    const g = ctx.createLinearGradient(0, 0, W, photoH);
    g.addColorStop(0, input.accent);
    g.addColorStop(1, "#14161d");
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, W, photoH);
  }
  const fade = ctx.createLinearGradient(0, photoH - 420, 0, photoH + 4);
  fade.addColorStop(0, "rgba(11,12,16,0)");
  fade.addColorStop(1, "rgba(11,12,16,1)");
  ctx.fillStyle = fade;
  ctx.fillRect(0, photoH - 420, W, 424);
  const top = ctx.createLinearGradient(0, 0, 0, 220);
  top.addColorStop(0, "rgba(11,12,16,0.55)");
  top.addColorStop(1, "rgba(11,12,16,0)");
  ctx.fillStyle = top;
  ctx.fillRect(0, 0, W, 220);

  // Stamp: the brand and date.
  ctx.fillStyle = "rgba(246,241,232,0.9)";
  ctx.font = `600 26px ${sans}`;
  ctx.textBaseline = "top";
  ctx.fillText("LUMEN", 64, 60);
  ctx.textAlign = "right";
  ctx.fillStyle = "rgba(246,241,232,0.7)";
  ctx.fillText(new Date().toLocaleDateString(undefined, { day: "numeric", month: "long", year: "numeric" }), W - 64, 60);
  ctx.textAlign = "left";

  // Title block.
  ctx.fillStyle = input.accent;
  ctx.font = `700 26px ${sans}`;
  ctx.fillText(input.kicker.toUpperCase().split("").join(String.fromCharCode(8202)), 64, photoH - 190);
  ctx.fillStyle = "#f6f1e8";
  ctx.font = `300 96px ${serif}`;
  ctx.fillText(input.title, 60, photoH - 150);

  // The guide's takeaway.
  let y = photoH + 40;
  if (input.quote) {
    ctx.fillStyle = input.accent;
    ctx.font = `400 110px ${serif}`;
    ctx.fillText("“", 52, y - 34);
    ctx.fillStyle = "rgba(246,241,232,0.94)";
    ctx.font = `italic 300 42px ${serif}`;
    for (const line of wrap(ctx, input.quote, W - 190, 4)) {
      ctx.fillText(line, 124, y);
      y += 56;
    }
  } else {
    ctx.fillStyle = "rgba(246,241,232,0.85)";
    ctx.font = `300 42px ${serif}`;
    ctx.fillText("Exploring, one question at a time.", 64, y);
    y += 56;
  }

  // Signature row.
  const rowY = H - 168;
  try {
    const face = await loadImage(input.portrait);
    ctx.save();
    ctx.beginPath();
    ctx.arc(64 + 44, rowY + 44, 44, 0, Math.PI * 2);
    ctx.clip();
    const s = Math.max(88 / face.width, 88 / face.height);
    ctx.drawImage(face, 64 + 44 - (face.width * s) / 2, rowY, face.width * s, face.height * s);
    ctx.restore();
  } catch {
    /* portrait optional */
  }
  ctx.strokeStyle = input.accent;
  ctx.lineWidth = 3;
  ctx.beginPath();
  ctx.arc(64 + 44, rowY + 44, 45, 0, Math.PI * 2);
  ctx.stroke();
  ctx.fillStyle = "#f6f1e8";
  ctx.font = `600 32px ${sans}`;
  ctx.fillText(`— ${input.guideName}`, 176, rowY + 8);
  ctx.fillStyle = "rgba(246,241,232,0.6)";
  ctx.font = `400 26px ${sans}`;
  ctx.fillText(input.guideRole, 176, rowY + 52);

  ctx.textAlign = "right";
  ctx.fillStyle = "#f6f1e8";
  ctx.font = `600 30px ${sans}`;
  ctx.fillText(`${input.found} of ${input.total}`, W - 64, rowY + 8);
  ctx.fillStyle = "rgba(246,241,232,0.6)";
  ctx.font = `400 26px ${sans}`;
  ctx.fillText(`${input.label.toLowerCase()} discovered`, W - 64, rowY + 52);

  ctx.textAlign = "left";
  ctx.fillStyle = "rgba(246,241,232,0.4)";
  ctx.font = `400 22px ${sans}`;
  ctx.fillText(`${input.site} · an AI guide made this with you; it can make mistakes`, 64, H - 52);

  return new Promise((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error("Couldn't create the image"))), "image/png"));
}
