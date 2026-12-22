// Offline stand-in for QuestionsGame.cs (open index.html?mock). Mimics YOUR hub:
// ShowQuestion(text, options) with plain option texts, answer = option text compared with Correct.
window.createMockConnection = () => {
  const h = {}; let state = "Disconnected"; let n = 0, lost = false;
  const Q = [
    { t: "Which planet is the Red Planet?", o: ["Venus", "Mars", "Jupiter", "Mercury"], c: "Mars" },
    { t: "2 + 2 * 2 = ?", o: ["8", "6", "4", "2"], c: "6" },
    { t: "Capital of Armenia?", o: ["Gyumri", "Vanadzor", "Yerevan", "Sevan"], c: "Yerevan" },
  ];
  const emit = (e, ...a) => setTimeout(() => (h[e] || []).forEach((f) => f(...a)), 30);
  const ask = () => emit("ShowQuestion", Q[n].t, Q[n].o);
  let score = 0;
  return {
    get state() { return state; },
    on(e, f) { (h[e] = h[e] || []).push(f); },
    onclose() {}, onreconnecting() {}, onreconnected() {},
    async start() { state = "Connected"; },
    async stop() { state = "Disconnected"; },
    async invoke(m, user, a) {
      if (m === "RegisterUser") {
        if (/^taken$/i.test(user.username)) { emit("UserWarning", "User already exists."); return false; }
        n = 0; score = 0; emit("PairLookUp", "Looking for pair.");
        setTimeout(() => { emit("PairFound", "Your pair is Bot"); ask(); }, 600); return true;
      }
      if (m === "StartAgain") { n = 0; score = 0; emit("PairLookUp", "Looking for pair."); setTimeout(() => { emit("PairFound", "Your pair is Bot"); ask(); }, 400); return; }
      if (m === "SendAndCheckAnswer") {
        const ok = String(a).toLowerCase() === Q[n].c.toLowerCase();
        if (!ok) { emit("ShowScore", false, score); setTimeout(() => emit("GameFinished", "You Lost"), 60); return false; }
        score++; emit("ShowScore", true, score); n++;
        if (n >= Q.length) setTimeout(() => emit("WhoWon", "You Won"), 60); else setTimeout(ask, 1200);
        return true;
      }
    },
  };
};
