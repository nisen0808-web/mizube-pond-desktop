const assert = require("node:assert/strict");
require("./intents.js");
const interpret = globalThis.TidalIntents.interpret;
const baseline = Object.freeze({ waves: 0.48, stars: 0.52, warmth: 0.5, mist: 0.23 });
const cases = [
  ["海浪调大一点，少点雾", { waves: 0.62, mist: 0.09 }],
  ["把海浪调到70%", { waves: 0.7 }],
  ["星光设置为百分之七十五", { stars: 0.75 }],
  ["海雾调到三成", { mist: 0.3 }],
  ["海浪设为0.75", { waves: 0.75 }],
  ["把色温设为0％", { warmth: 0 }],
  ["海浪提高20%", { waves: 0.68 }],
  ["星光减少百分之十", { stars: 0.42 }],
  ["海浪调到100%，然后把星光关掉", { waves: 1, stars: 0 }],
  ["关闭海雾", { mist: 0 }],
  ["不要雾", { mist: 0 }],
  ["画面冷一点", { warmth: 0.36 }],
  ["暖一点", { warmth: 0.64 }],
  ["让海面暖一点", { warmth: 0.64 }],
  ["把海浪调大并把雾调低", { waves: 0.62, mist: 0.09 }],
  ["不要流星也不要雾", { mist: 0 }],
  ["可以把海浪调大一点吗？", { waves: 0.62 }],
  ["别让海浪太大", { waves: 0.30 }],
  ["来一颗流星", {}, "meteor"],
  ["不要流星", {}],
  ["扔一颗石子", {}, "ripple"],
  ["触发涟漪，同时把海浪调小一点", { waves: 0.34 }, "ripple"],
  ["星光调到一半", { stars: 0.5 }],
  ["切到暴风雨", { waves: 0.93, stars: 0.18, warmth: 0.26, mist: 0.68 }],
  ["我想看海边的夕阳", { waves: 0.36, stars: 0.27, warmth: 0.89, mist: 0.22 }],
  ["我想看深夜的海", { waves: 0.36, stars: 0.89, warmth: 0.25, mist: 0.16 }],
  ["给我一个安静的海边", { waves: 0.18, stars: 0.53, warmth: 0.48, mist: 0.15 }],
  ["恢复默认", baseline]
];
for (const [phrase, changes, event] of cases) {
  const result = interpret(phrase, baseline);
  assert.ok(result, phrase);
  assert.deepEqual(result.state, { ...baseline, ...changes }, phrase);
  assert.equal(result.event, event, phrase);
  assert.equal(typeof result.reply, "string");
}
const abstain = [
  "", null, "你是谁", "我想聊聊工作", "雾为什么会出现？", "流星是什么？", "海浪有多大",
  "你觉得海浪大吗", "今晚什么时候有流星", "如果海浪大一点会怎样", "我喜欢海浪",
  "雾调到101%", "不要把雾调到30%", "海浪调到-20%", "别减少星光", "画面亮一点",
  "把海浪调大，然后聊聊工作", "数数这里有几个星星",
];
for (const phrase of abstain) assert.equal(interpret(phrase, baseline), null, phrase);
const high = interpret("把海浪调大一点", { ...baseline, waves: 0.98 });
assert.equal(high.state.waves, 1);
assert.deepEqual(interpret("不要流星", null).state, baseline);
console.log((cases.length + abstain.length + 2) + " intent checks passed");
