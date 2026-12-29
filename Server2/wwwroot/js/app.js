(() => {
  "use strict";

  // ---- config --------------------------------------------------------------
  const HUB_URL = "/QuizGameHub"; // same origin as the Server2 project
  const useMock = new URLSearchParams(location.search).has("mock");
  const REVEAL_MS = 1600;           // how long the round result stays on screen

  // ---- helpers -------------------------------------------------------------
  const $ = (id) => document.getElementById(id);
  const screens = ["login", "lobby", "game", "result"];
  const show = (name) => screens.forEach((s) => $("screen-" + s).classList.toggle("active", s === name));

  function toast(msg) {
    const t = $("toast");
    t.textContent = msg;
    t.hidden = false;
    clearTimeout(toast._t);
    toast._t = setTimeout(() => (t.hidden = true), 3500);
  }
  function setConn(on, text) {
    $("conn").className = "conn " + (on ? "on" : "off");
    $("connText").textContent = text;
  }
  const initial = (n) => (n || "?").trim().charAt(0).toUpperCase() || "?";

  // ---- state ---------------------------------------------------------------
  let user = null;       // { username, answers }
  let score = 0;
  let qCount = 0;
  let answered = false;
  let myLetter = null;
  let countdown = null;
  let revealUntil = 0;   // keeps the round result visible before the next screen

  const connection = useMock
    ? window.createMockConnection()
    : new signalR.HubConnectionBuilder().withUrl(HUB_URL).withAutomaticReconnect().build();

  const makeUser = (name) => ({ username: name, answers: {} });

  // run fn once the round result has been on screen long enough
  function afterReveal(fn) {
    const wait = revealUntil - Date.now();
    wait > 0 ? setTimeout(fn, wait) : fn();
  }

  // ---- timer (fuse bar) ----------------------------------------------------
  function startTimer(seconds) {
    stopTimer();
    const bar = $("timerBar"), box = $("timer"), txt = $("timerText");
    let left = seconds;
    box.classList.remove("low");
    bar.style.transition = "none";
    bar.style.transform = "scaleX(1)";
    txt.textContent = left;
    void bar.getBoundingClientRect();
    bar.style.transition = "";
    countdown = setInterval(() => {
      left--;
      txt.textContent = Math.max(left, 0);
      bar.style.transform = "scaleX(" + Math.max(left, 0) / seconds + ")";
      box.classList.toggle("low", left <= 5);
      if (left <= 0) {
        stopTimer();
        lockOptions();
        if (!answered) setFeedback("Time's up. Waiting for the result…", "bad");
      }
    }, 1000);
  }
  function stopTimer() { clearInterval(countdown); countdown = null; }

  function lockOptions() { document.querySelectorAll(".opt").forEach((o) => (o.disabled = true)); }
  function setFeedback(text, kind) {
    const fb = $("feedback");
    fb.className = "feedback" + (kind ? " " + kind : "");
    fb.textContent = text;
  }

  // ---- server -> client events (names match QuestionsGame.cs) --------------
  connection.on("PairLookUp", () => {
    $("lobbyTitle").textContent = "Finding your opponent";
    $("lobbySub").textContent = "You'll start as soon as another player joins.";
    show("lobby");
  });

  connection.on("PairFound", (msg) => {
    const m = /Your pair is\s+(.+)$/i.exec(msg || "");
    const opp = m ? m[1] : "Opponent";
    $("oppName").textContent = opp;
    $("oppAvatar").textContent = initial(opp);
    $("lobbyOpp").textContent = initial(opp);
    $("lobbyOpp").classList.remove("searching");
    $("lobbyTitle").textContent = "Opponent found";
    $("lobbySub").textContent = msg;
    score = 0; qCount = 0;
    $("meScore").textContent = 0;
  });

  // Both players receive the same question at the same moment.
  connection.on("ShowQuestion", (text, options, time) => afterReveal(() => {
    qCount++;
    answered = false;
    myLetter = null;
    document.body.className = "";
    $("qNumber").textContent = "Question " + qCount;
    $("questionText").textContent = text;
    setFeedback("", "");

    const box = $("options");
    box.innerHTML = "";
    options.forEach((raw, i) => {
      // server sends "A) text"; the answer you send back is the letter
      const m = /^\s*([A-Za-z])\)\s*(.*)$/.exec(raw);
      const letter = m ? m[1].toUpperCase() : String.fromCharCode(65 + i);
      const label = m ? m[2] : raw;
      const b = document.createElement("button");
      b.className = "opt";
      b.type = "button";
      b.dataset.letter = letter;
      b.innerHTML = '<span class="key"></span><span class="label"></span>';
      b.querySelector(".key").textContent = letter;
      b.querySelector(".label").textContent = label;
      b.addEventListener("click", () => submit(b, letter));
      box.appendChild(b);
    });

    show("game");
    startTimer(time);
  }));

  // Sent to both players when the round ends: was MY answer correct, and my total.
  connection.on("ShowScore", (correct, newScore) => {
    stopTimer();
    lockOptions();
    $("timerText").textContent = "0";
    $("timerBar").style.transform = "scaleX(0)";
    score = newScore;
    $("meScore").textContent = score;
    revealUntil = Date.now() + REVEAL_MS;

    const picked = document.querySelector(".opt.selected");
    if (picked) picked.classList.add(correct ? "right" : "wrong");
    if (correct) setFeedback("Correct", "good");
    else setFeedback(picked ? "Wrong answer" : "No answer in time", "bad");
  });

  const finish = (outcome, title, sub) => afterReveal(() => {
    stopTimer();
    document.body.className = outcome;
    $("resultIcon").textContent = { win: "🏆", lose: "💥", draw: "🤝" }[outcome];
    $("resultTitle").textContent = title;
    $("resultSub").textContent = sub;
    $("finalScore").textContent = score;
    show("result");
  });
  connection.on("WhoWon", () => finish("win", "You won", "Your opponent slipped up and you didn't."));
  connection.on("GameFinished", (msg) => {
    if (/draw/i.test(msg || "")) finish("draw", "It's a draw", "You both missed the same round.");
    else finish("lose", "You lost", "Shake it off and go again.");
  });

  connection.on("UserWarning", (msg) => {
    show("login");
    const err = $("loginError");
    err.textContent = (msg || "Username unavailable") + " Please pick another.";
    err.hidden = false;
    $("joinBtn").disabled = false;
    $("username").focus();
    $("username").select();
  });

  // ---- client -> server ----------------------------------------------------
  async function submit(btn, letter) {
    if (answered) return;
    answered = true;
    myLetter = letter;
    lockOptions();
    btn.classList.add("selected");
    setFeedback("Answer locked in. Waiting for the round to end…", "");
    try {
      const ok = await connection.invoke("SendAnswer", user, letter);
      if (ok === false) setFeedback("Too late. The server didn't accept that answer.", "bad");
    } catch (e) {
      toast("Could not send answer: " + e.message);
    }
  }

  $("loginForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const name = $("username").value.trim();
    if (!name) return;
    $("loginError").hidden = true;
    $("joinBtn").disabled = true;
    user = makeUser(name);
    $("meName").textContent = name;
    $("meAvatar").textContent = initial(name);
    $("lobbyMe").textContent = initial(name);
    $("lobbyOpp").textContent = "?";
    $("lobbyOpp").classList.add("searching");
    try {
      if (connection.state !== "Connected") await connection.start();
      setConn(true, "Connected");
      show("lobby");
      // On a duplicate name the server pushes "UserWarning" and returns false.
      const ok = await connection.invoke("RegisterUser", user);
      if (!ok) $("joinBtn").disabled = false;
    } catch (err) {
      show("login");
      $("joinBtn").disabled = false;
      $("loginError").textContent = "Cannot reach the server. Is it running? (" + err.message + ")";
      $("loginError").hidden = false;
    }
  });

  $("againBtn").addEventListener("click", async () => {
    score = 0; qCount = 0;
    $("meScore").textContent = 0;
    document.body.className = "";
    $("lobbyTitle").textContent = "Finding your opponent";
    $("lobbySub").textContent = "You'll start as soon as another player joins.";
    $("lobbyOpp").textContent = "?";
    $("lobbyOpp").classList.add("searching");
    show("lobby");
    try { await connection.invoke("StartAgain", user); }
    catch (e) { toast("Could not restart: " + e.message); show("result"); }
  });

  $("quitBtn").addEventListener("click", async () => {
    await connection.stop();
    setConn(false, "Offline");
    document.body.className = "";
    $("joinBtn").disabled = false;
    show("login");
  });

  connection.onclose?.(() => setConn(false, "Offline"));
  connection.onreconnecting?.(() => setConn(false, "Reconnecting…"));
  connection.onreconnected?.(() => setConn(true, "Connected"));

  // Press A-D (or 1-4) to answer
  document.addEventListener("keydown", (e) => {
    if (!$("screen-game").classList.contains("active") || answered) return;
    const k = e.key.toUpperCase();
    const letter = "1234".includes(k) && k.length === 1 ? "ABCD"["1234".indexOf(k)] : k;
    const b = document.querySelector('.opt[data-letter="' + letter + '"]');
    if (b && !b.disabled) b.click();
  });

  if (useMock) toast("Mock mode: no server needed");
})();
