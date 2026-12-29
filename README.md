[MultiplayerGame-README.md](https://github.com/user-attachments/files/36958404/MultiplayerGame-README.md)

# Duel Quiz - real-time 1v1 multiplayer quiz

A real-time two-player quiz game built with **ASP.NET Core**, **SignalR** and **Entity Framework Core**. Two players are matched automatically and answer questions from a SQL Server database. Answer wrong, or run out of time, and the duel is over.

The repository contains two server projects that implement the same game idea in two different ways, plus console clients for testing:

| Project | What it is |
| --- | --- |
| `Server2` | Synchronized duel: both players get the same question at the same moment, with one server-side timer per game. Includes a browser front end. |
| `Sever` | The first version: each player moves through the questions at their own pace, and the first to answer everything correctly wins. |
| `Client`, `GameClient` | Console clients that connect to the `Sever` hub. |

## How a duel works in Server2

1. A player enters a name and joins. The server keeps them in a lobby until another player is available.
2. When two players are paired, both receive the **same question at the same time** with the same countdown.
3. Each player picks an answer (A, B, C or D). The server stores it and checks both answers when the timer ends.
4. If **both are correct**, both scores go up and, after a short pause to show the result, the next question starts.
5. If **one player misses** (wrong answer or no answer), the other wins. If **both miss**, the game is a draw.
6. If both players answer every question correctly, the higher score wins, and equal scores are a draw.
7. If a player leaves during a game, their opponent wins. Players can press **Play again** to look for a new opponent.

## How a duel works in Server

1. Players join and are paired automatically.
2. Each player gets their own random order of the questions and answers at their own pace. The question and its time limit come from the database.
3. A correct answer adds a point and the next question follows right away.
4. The first player to answer all the questions correctly wins. A wrong answer or a timeout loses the game for that player.
5. After a game, players can press **Play again** to look for a new opponent.

## Features

- Automatic matchmaking between waiting players
- Questions, options and time limits stored in SQL Server
- Live connection status, scores and an animated countdown in the browser front end
- Responsive front end for desktop and phone, served by the same app (`Server2`)
- Console clients for testing the hub without a browser (`Sever`)

## Tech stack

| Part | Technology |
| --- | --- |
| Server | ASP.NET Core (.NET 10), SignalR |
| Data | Entity Framework Core, SQL Server |
| Front end | HTML, CSS and vanilla JavaScript in `wwwroot`, SignalR JavaScript client |
| Console clients | .NET console apps |

## Solution structure

```
ServerClient.slnx
├── Server2/                      Synchronized duel
│   ├── QuizGameHub.cs              SignalR hub: receives calls and passes them to the service
│   ├── Services/
│   │   └── GameManagingService.cs  Game logic: pairing, rounds, timer, scoring, game end
│   ├── Player.cs, PlayersGroup.cs  Game state
│   ├── Question.cs, QuestionOption.cs, MultiplayerDbContext.cs   Data model
│   ├── Program.cs
│   └── wwwroot/                    Browser front end (index.html, css/style.css, js/app.js, js/mock.js)
├── Sever/                        First version of the server
│   ├── QuestionsGame.cs            SignalR hub with the game logic
│   ├── Player.cs, Players.cs       Game state
│   ├── Question.cs, QuestionOption.cs, MultiplayerDbContext.cs, Migrations/   Data model
│   ├── Program.cs
│   └── wwwroot/                    Browser front end for this version
├── Client/                       Console client
└── GameClient/                   Console client with a timer
```

## Data model

| Table | Columns |
| --- | --- |
| `Questions` | `Id`, `Text`, `Correct`, `Time` |
| `QuestionOptions` | `Id`, `Text`, `QuestionId` |

- `Correct` is the letter of the right option: `A`, `B`, `C` or `D`.
- Options are shown in order of their `Id`, so the first option is A, the second is B, and so on.
- `Time` is the number of seconds players have for the question. In `Server2`, `0` means 15 seconds.

## SignalR API

**Server2** - hub at `/QuizGameHub`

| Direction | Name | Description |
| --- | --- | --- |
| Client to server | `RegisterUser(Player user)` | Join with a username and start looking for an opponent. Returns `false` if the name is taken |
| Client to server | `SendAnswer(Player user, string answer)` | Send the chosen letter for the current question |
| Client to server | `StartAgain(Player user)` | Look for a new opponent after a game |
| Server to client | `PairLookUp`, `PairFound` | Waiting for an opponent, opponent found |
| Server to client | `ShowQuestion(text, options, seconds)` | New question for both players |
| Server to client | `ShowScore(isCorrect, score)` | Result of the round for this player |
| Server to client | `WhoWon`, `GameFinished` | This player won, or lost or drew |
| Server to client | `UserWarning` | Problem, for example the username is already taken |

**Sever** - hub at `/QuestionsGame`

The same events, with `SendAndCheckAnswer(Player user, string answer)` for answers, and `FindPair` and `RequestQuestion` that clients can call directly. A client that times out sends the answer `"Timeout"`.

## Design notes

- **Server2:** a hub instance exists only for one call, so all game state and the timers live in a singleton, `GameManagingService`. It sends messages through `IHubContext` and reads the database in its own scope, so the timer keeps working after a call has ended. The hub only forwards calls to it.
- **Sever:** the game logic is inside the hub, and each player's progress is independent.
- Game state (users, pairs, scores) is kept **in memory**. Restarting the server ends all running games. Only the questions are stored in the database.
- Pairing and answer handling use a lock, so two players can never take the same opponent.

Thank You.
