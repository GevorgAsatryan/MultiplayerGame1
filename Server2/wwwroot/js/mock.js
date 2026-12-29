// Dev-only fake hub that behaves like Server2: both players get a question at
// once, and the server ends the round on its own timer.
// Open  http://localhost:5286/?mock   (add &draw to preview the draw screen)
window.createMockConnection = function () {
  const handlers = {};
  const wantDraw = new URLSearchParams(location.search).has("draw");
  const Qs = [
    ["Two days ago, I was 25 years old, and next year I will be 28. What day is my birthday?", ["A) January 1", "B) February 29", "C) December 30", "D) December 31"], "D", 6],
    ["You are running a race and you overtake the person in second place. What place are you in now?", ["A) 1st", "B) 2nd", "C) 3rd", "D) Last"], "B", 6],
    ["Mary's father has 5 daughters: Chacha, Cheche, Chichi, Chocho, and...?", ["A) Chuchu", "B) Mary", "C) Anna", "D) Lily"], "B", 6],
  ];
  let i = 0, score = 0, state = "Disconnected", mine = null, timer = null;
  const emit = (n, ...a) => handlers[n] && handlers[n](...a);
  function ask() {
    mine = null;
    const [text, opts, , t] = Qs[i];
    setTimeout(() => emit("ShowQuestion", text, opts, t), 300);
    timer = setTimeout(endRound, 300 + t * 1000);
  }
  function endRound() {
    const ok = mine && mine.toUpperCase() === Qs[i][2];
    if (ok) score++;
    emit("ShowScore", !!ok, score);
    if (ok) { i++; i < Qs.length ? ask() : emit("WhoWon", "You Won"); }
    else emit("GameFinished", wantDraw ? "Draw" : "You Lost");
  }
  return {
    get state() { return state; },
    on(n, f) { handlers[n] = f; },
    onclose() {}, onreconnecting() {}, onreconnected() {},
    async start() { state = "Connected"; },
    async stop() { state = "Disconnected"; clearTimeout(timer); },
    async invoke(method, _user, answer) {
      if (method === "RegisterUser") {
        setTimeout(() => emit("PairLookUp", "Looking for pair."), 100);
        setTimeout(() => { emit("PairFound", "Your pair is Alex"); i = 0; score = 0; ask(); }, 1800);
        return true;
      }
      if (method === "SendAnswer") { if (mine) return false; mine = answer; return true; }
      if (method === "StartAgain") { i = 0; score = 0; setTimeout(() => { emit("PairFound", "Your pair is Alex"); ask(); }, 1500); }
    },
  };
};
