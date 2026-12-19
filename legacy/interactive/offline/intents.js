/* Small, local Chinese scene-command recognizer. No model server is needed. */
(function (root) {
  "use strict";

  const defaults = Object.freeze({ waves: 0.48, stars: 0.52, warmth: 0.5, mist: 0.23 });
  const parameters = {
    waves: { label: "海浪", noun: /海浪|波浪|浪花|浪头|海面|海水|浪|海潮|潮汐/ },
    stars: { label: "星光", noun: /星光|星星|星空|星辰|繁星|星点/ },
    warmth: { label: "暖色", noun: /色温|暖|冷|凉一点|凉些|凉点/ },
    mist: { label: "海雾", noun: /海雾|薄雾|雾气|水雾|浓雾|云雾|雾|朦胧/ }
  };
  const presets = {
    calm: { label: "静海", state: { waves: 0.18, stars: 0.53, warmth: 0.48, mist: 0.15 } },
    storm: { label: "风暴", state: { waves: 0.93, stars: 0.18, warmth: 0.26, mist: 0.68 } },
    night: { label: "星夜", state: { waves: 0.36, stars: 0.89, warmth: 0.25, mist: 0.16 } },
    warm: { label: "落日", state: { waves: 0.36, stars: 0.27, warmth: 0.89, mist: 0.22 } },
    default: { label: "初始场景", state: defaults }
  };
  // Character n-gram prototypes let short paraphrases match without word segmentation.
  // Imperative and topic checks below keep unrelated chat out of this recognizer.
  const examples = {
    calm: ["切换静海", "安静模式", "宁静模式", "平静模式", "平静的海湾", "放松模式", "舒缓模式", "来点宁静的氛围", "海边放松一下", "想看风平浪静的海边", "给我一个安静的海边", "让整个场景安静下来"],
    storm: ["切换风暴模式", "风暴来临", "暴风雨场景", "来一场风暴", "切到暴风雨", "换成狂风巨浪", "让海上风起浪涌", "我想看惊涛骇浪", "风暴之夜"],
    night: ["切换星夜模式", "夜晚模式", "夜景模式", "星空模式", "切换到深夜", "看一片夜空", "繁星之夜", "给我一片宁静的夜空", "换成满天繁星的夜晚", "我想看深夜的海"],
    warm: ["切换落日模式", "黄昏模式", "暖色模式", "日落场景", "切换成夕阳", "换成落日余晖", "来一场海上日落", "我想看海边的夕阳", "给我一个温暖的黄昏", "让夕阳染红海面"],
    default: ["恢复默认", "重置场景", "还原桌面设置", "重置桌面", "恢复原样", "回到原来的样子"]
  };
  const presetAlias = {
    calm: /风平浪静|静海|平静模式|舒缓模式|放松模式|宁静模式|安静模式/,
    storm: /风暴|暴风雨|惊涛骇浪|狂风巨浪|风起浪涌/,
    night: /星夜|夜景|星空模式|夜晚模式|深夜模式|繁星之夜|满天繁星的夜晚/,
    warm: /落日|日落|夕阳|晚霞|黄昏|暖色模式/,
    default: /恢复默认|重置场景|重置桌面|还原场景|还原桌面设置|恢复原样/
  };

  function clamp(value) {
    return Math.min(1, Math.max(0, Math.round(value * 100) / 100));
  }
  function safeState(source) {
    const state = {};
    for (const key of Object.keys(defaults)) {
      const value = source && source[key];
      state[key] = Number.isFinite(value) ? clamp(value) : defaults[key];
    }
    return state;
  }
  function normalize(text) {
    return text.normalize("NFKC").toLowerCase().replace(/\s+/g, "").replace(/[。！!]+$/g, "");
  }
  function grams(text) {
    const result = new Map();
    for (let n = 1; n <= 2; n++) {
      for (let i = 0; i + n <= text.length; i++) {
        const token = text.slice(i, i + n);
        result.set(token, (result.get(token) || 0) + (n === 1 ? 0.65 : 1.4));
      }
    }
    return result;
  }
  function similarity(a, b) {
    let dot = 0, lenA = 0, lenB = 0;
    for (const [k, v] of a) { dot += v * (b.get(k) || 0); lenA += v * v; }
    for (const v of b.values()) lenB += v * v;
    return lenA && lenB ? dot / Math.sqrt(lenA * lenB) : 0;
  }
  const prototypes = Object.entries(examples).map(([key, list]) => [key, list.map(grams)]);
  const requestPrefix = /^(?:请|麻烦|帮我|给我|我要|我想|能否|能不能|可以|把|让|来|调|改|换|切|进入|恢复|重置|还原|回到|打开|开启|看一|看看|加|减|关|取消|去掉|不要|不想要|别|移除|清除|隐藏|增加|降低|增强|减弱|升高|提高|少|多|再|设为|设成)/;
  function detectPreset(text) {
    if (/不|别|取消|关闭|关掉/.test(text)) return null;
    for (const [key, re] of Object.entries(presetAlias)) {
      const m = re.exec(text);
      if (m && (m[0] === text || requestPrefix.test(text) || /模式$|场景$/.test(text))) return key;
    }
    const features = grams(text);
    const scores = prototypes.map(([key, vectors]) =>
      [key, Math.max(...vectors.map(vector => similarity(features, vector)))]
    ).sort((a, b) => b[1] - a[1]);
    return scores[0][1] >= 0.59 && scores[0][1] - scores[1][1] >= 0.10 &&
      (requestPrefix.test(text) || /模式$|场景$/.test(text)) ? scores[0][0] : null;
  }
  function number(raw) {
    if (/^\d/.test(raw)) return Number(raw);
    const digits = "零一二三四五六七八九";
    raw = raw.replace(/两/g, "二");
    if (raw === "一百" || raw === "百") return 100;
    if (raw.includes("十")) {
      const [tens, ones] = raw.split("十");
      return (tens ? digits.indexOf(tens) : 1) * 10 + (ones ? digits.indexOf(ones) : 0);
    }
    const values = [...raw].map(ch => digits.indexOf(ch));
    return values.some(v => v < 0) ? NaN : Number(values.join(""));
  }
  const numeric = "(\\d+(?:\\.\\d+)?|[零一二两三四五六七八九十百]+)";
  function explicitLevel(text) {
    const percent = new RegExp("百分之" + numeric + "|" + numeric + "%").exec(text);
    const tenth = new RegExp(numeric + "成").exec(text);
    const absolute = new RegExp("(?:调到|调至|设到|设为|设置为|设成|改为|降到|升到|加到|减到)" + numeric).exec(text);
    const relative = /(?:提高|增加|加强|降低|减少|减弱|调[大小高低]|加|减|多|少|再[大小浓淡强弱亮暗]|比现在[大小浓淡强弱亮暗])(?:了)?(?:\d|百分之)/.test(text);
    if (percent) return { amount: number(percent[1] || percent[2]) / 100, relative };
    if (tenth) return { amount: number(tenth[1]) / 10, relative };
    if (absolute) return { amount: /^0\./.test(absolute[1]) ? Number(absolute[1]) : number(absolute[1]) / 100, relative: false };
    return null;
  }
  const lower = /(?:减[小少弱淡低]|降低|更低|低些|低点|低一点|调低|调暗|变暗|暗点|少|削弱|减|弱|小|暗|淡|稀|冷|凉|清晰|清澈|平静|平缓|平息|柔和|平稳|慢)/;
  const higher = /(?:增|调高|提高|升高|更高|加|多|强|大|亮|浓|更暖|暖些|暖点|暖一点|调暖|变暖|再暖|温暖一点|热烈|翻涌|汹涌|激烈|明显|开大)/;
  const none = /(?:关闭|关掉|关了|关上|去掉|去除|移除|清除|消除|取消|清空|别显示|不要(?:有|出现|显示)?|不想要|隐藏|散去|散开|散掉|消散|无雾|无浪|没有雾|没有星星)/;
  const doubleNegative = /(?:不要|不用|别|不想)(?:再|继续)?(?:增[加强]|减[少弱]|调[大小高低]|开[启大]|关[闭掉]|变[淡浓])/;

  function target(text, key, current) {
    if (doubleNegative.test(text) || /(?:不要|别|不用).*(?:调到|设成|设为|%|百分之)/.test(text) || /-\d/.test(text)) return null;
    if (/一半|半开|中等|适中/.test(text)) return 0.5;
    const explicit = explicitLevel(text);
    if (explicit) {
      if (explicit.amount < 0 || explicit.amount > 1 || !Number.isFinite(explicit.amount)) return null;
      const sign = lower.test(text) ? -1 : 1;
      return explicit.relative ? clamp(current + sign * explicit.amount) : clamp(explicit.amount);
    }
    if (/(?:别|不要)(?:让.{1,8})?(?:太|那么)/.test(text)) {
      if (/(?:大|亮|浓|强|暖|多)/.test(text)) return clamp(current - 0.18);
      if (/(?:小|暗|淡|弱|冷|少)/.test(text)) return clamp(current + 0.18);
      return null;
    }
    if (none.test(text) || /最低|最弱|最少|最小|最淡|最冷|归零|完全平静/.test(text)) return 0;
    if (/最[大强高亮多浓暖]|开满|拉满|全开|开到顶/.test(text)) return 1;
    if (/打开|开启|恢复|显示/.test(text) && !/多|少|更/.test(text)) return Math.max(current, defaults[key]);
    const large = /大幅|大大|大很多|猛烈|大一些些|大一截|很多|明显/.test(text);
    const step = large ? 0.3 : 0.14;
    const direction = lower.test(text) ? -1 : higher.test(text) ? 1 : 0;
    return direction ? clamp(current + direction * step) : null;
  }
  function clauses(text) {
    return text
      .replace(/(?:然后|同时|顺便|并且|再把|再将|也把|并把|以及把|也不要|再来一)/g, match =>
        match === "也不要" ? "，不要" : match === "再来一" ? "，来一" : "，")
      .split(/[，,、。；;！!]+/).filter(Boolean);
  }
  function interpret(value, source) {
    if (typeof value !== "string" || value.length > 200) return null;
    let text = normalize(value);
    if (!text) return null;
    // Requests in polite question form are allowed; informational questions are not commands.
    if (/为什么|为何|怎么回事|是什么|是什么样|怎样形成|怎么形成|什么时候|哪里|你知道|你觉得|有多大|有多高|有多少|解释|介绍|聊聊|讲讲|写一|告诉我|看起来|我喜欢|我讨厌/.test(text)) return null;
    if (/[?？吗么]/.test(text)) {
      if (!/^(?:请问)?(?:可以|能不能|能否|可不可以|能帮我|能把|能让)/.test(text)) return null;
      text = text.replace(/[?？吗]+$/g, "");
    }
    if (/如果|假如|假设|比如|因为|是不是|会不会|是否/.test(text)) return null;
    const state = safeState(source);
    const replies = [];
    let event;
    for (const part of clauses(text)) {
      const kind = /流星|陨星/.test(part) ? "meteor" : /涟漪|波纹|(?:扔|抛|投).{0,5}石[子头]/.test(part) ? "ripple" : "";
      if (kind) {
        const name = kind === "meteor" ? "流星" : "涟漪";
        if (none.test(part) || /别放|别来|先别|不要|不用/.test(part)) {
          replies.push("这次跳过" + name);
        } else {
          if (event && event !== kind) return null;
          if (!(part === name || requestPrefix.test(part) || /^(?:扔|抛|投)|划过|划一道|来一|落下|触发|来颗|飞过|荡开|泛起|出现/.test(part))) return null;
          event = kind;
          replies.push(kind === "meteor" ? "看那颗划过天空的流星" : "海面泛起了一圈涟漪");
        }
        continue;
      }
      const preset = detectPreset(part);
      if (preset) {
        Object.assign(state, presets[preset].state);
        replies.push("已切换到" + presets[preset].label);
        continue;
      }
      let keys = Object.keys(parameters).filter(key => parameters[key].noun.test(part));
      if (keys.includes("warmth") && /海[水面天]/.test(part) && !/海浪|浪花|波浪/.test(part)) {
        keys = keys.filter(key => key !== "waves");
      }
      if (!keys.length) return null;
      // A bare noun or a conversational declaration should never change the wallpaper.
      if (!requestPrefix.test(part) && !/^(?:海浪|浪|海水|海面|波浪|暖|冷|色温|色调|画面|天空|星光|星星|星空|星辰|海雾|雾|水雾|薄雾|无雾|无浪)/.test(part)) return null;
      for (const key of keys) {
        const result = target(part, key, state[key]);
        if (result === null) return null;
        state[key] = result;
        replies.push(parameters[key].label + " " + Math.round(result * 100) + "%");
      }
    }
    if (!replies.length) return null;
    return { state, ...(event ? { event } : {}), reply: replies.join("，") + "。" };
  }
  root.TidalIntents = Object.freeze({ interpret });
})(globalThis);
