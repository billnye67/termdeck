const fs = require('fs');
const path = require('path');

const appRoot = path.resolve(__dirname, '..');
const statePath = path.join(appRoot, 'state.json');
const autoPath = path.join(__dirname, 'auto-memories.json');

function readJson(file, fallback) {
  try { return JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '')); }
  catch { return fallback; }
}

function writeJson(file, value) {
  const temporary = `${file}.${process.pid}.tmp`;
  fs.writeFileSync(temporary, JSON.stringify(value, null, 2), 'utf8');
  fs.copyFileSync(temporary, file);
  fs.unlinkSync(temporary);
}

function clean(text, limit = 700) {
  return String(text || '')
    .replace(/```[\s\S]*?```/g, ' ')
    .replace(/\x1b\[[0-?]*[ -\/]*[@-~]/g, '')
    .replace(/\s+/g, ' ').trim().slice(0, limit);
}

function automaticMemory(input) {
  const finalText = clean(input.last_assistant_message || input.response || input.message || '', 420);
  if (finalText.length < 30) return;
  const state = readJson(statePath, {});
  const cwd = String(input.cwd || '');
  const sessionId = String(input.session_id || input.sessionId || 'unknown');
  const pane = (state.panes || []).find(item =>
    item.sessionId === sessionId ||
    (item.cwd && cwd && item.cwd.toLowerCase() === cwd.toLowerCase()));
  const goal = clean(pane?.goal || '', 220);
  const text = goal ? `Task: ${goal}. Latest outcome: ${finalText}` : `Latest outcome: ${finalText}`;
  const memories = readJson(autoPath, []);
  const id = `auto-${sessionId}`;
  const record = { id, text, scopePath: cwd || null, automatic: true, updatedAt: new Date().toISOString() };
  const index = memories.findIndex(item => item.id === id);
  if (index >= 0) memories[index] = record; else memories.push(record);
  writeJson(autoPath, memories.slice(-100));
}

function relevantMemory(input) {
  const state = readJson(statePath, {});
  const hidden = new Set(state.hiddenAutoMemories || []);
  const all = [...(state.memories || []), ...(state.agentMemories || []), ...readJson(autoPath, []).filter(item => !hidden.has(item.id))];
  const prompt = String(input.prompt || '');
  const cwd = String(input.cwd || '').toLowerCase();
  const words = new Set(prompt.toLowerCase().match(/[a-z0-9_-]{3,}/g) || []);
  const ranked = all.map(memory => {
    if (memory.scopePath && !cwd.startsWith(String(memory.scopePath).toLowerCase())) return { memory, score: -1 };
    const textWords = memory.text.toLowerCase().match(/[a-z0-9_-]{3,}/g) || [];
    const overlap = textWords.reduce((count, word) => count + (words.has(word) ? 1 : 0), 0);
    return { memory, score: overlap + (memory.pinned ? 3 : 0) };
  }).filter(item => item.score > 0).sort((a, b) => b.score - a.score).slice(0, 4);
  if (!ranked.length) return;
  const context = 'Relevant TermDeck memory:\n' + ranked.map(item => `- ${String(item.memory.text).slice(0, 500)}`).join('\n');
  process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'UserPromptSubmit', additionalContext: context } }));
}

let raw = '';
process.stdin.setEncoding('utf8');
process.stdin.on('data', chunk => raw += chunk);
process.stdin.on('end', () => {
  try {
    if (process.env.TERMDECK_MEMORY !== '1') return;
    const input = JSON.parse(raw || '{}');
    const event = input.hook_event_name || input.hookEventName;
    if (event === 'Stop') automaticMemory(input);
    else if (event === 'UserPromptSubmit') relevantMemory(input);
  } catch { process.exitCode = 0; }
});
