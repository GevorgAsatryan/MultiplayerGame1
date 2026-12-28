# Quiz Tournament - real-time multiplayer quiz with an admin panel

A multiplayer quiz platform built with **ASP.NET Core**, **SignalR**, **Entity Framework Core** and **JWT authentication**. Admins create quizzes and questions. Players register, join a quiz and answer questions live. When everyone has finished, the server ranks the players and announces the winner, with a tie-break round if needed.

## Features

**For players**
- Register and log in (JWT)
- Browse available quizzes, register for one, and press **Play** when it starts
- Join a quiz group over SignalR and see the other players
- Answer questions with a timer; a timeout counts as a missed answer
- Live final ranking and winner; a **tie-break** round when players share the top score
- Add the quiz to a calendar, and see a streak badge, sounds and confetti

**For admins**
- Separate admin registration and login
- Create, edit and delete quizzes with a topic, a registration date, a start date and an end date
- Add, edit and delete multiple-choice and text questions with a time limit
- Mark a question as **additional**: additional questions are used only for tie-breaks
- See the results of a quiz in the panel: scores, correct and incorrect answers, and timeouts per player
- A quiz that has ended is locked and can no longer be edited or deleted

**General**
- The front end is available in **English, Armenian and Russian**
- Responsive pages for desktop and phone

## How a quiz works

1. An admin creates a quiz with three dates: when **registration** opens, when the quiz **starts**, and when it **ends**.
2. Players register for the quiz (`JoinQuiz`) after registration opens.
3. When the quiz starts, players press **Play** and join the quiz group over SignalR.
4. Each player receives the regular questions one at a time (additional questions are skipped) and answers within the time limit.
5. When all players in the group have finished, the server compares scores:
   - **One highest score:** that player wins and the quiz ends.
   - **A tie:** the tied players get the additional questions as tie-break rounds.
   - **A tie and no additional question left:** the quiz ends with several winners.
6. When the quiz ends, the server sets its end date, and the quiz becomes read-only.

## Tech stack

| Part | Technology |
| --- | --- |
| Server | ASP.NET Core (.NET 10), SignalR |
| Data | Entity Framework Core, SQL Server |
| Authentication | ASP.NET Core Identity, JWT bearer tokens (roles: `Admin`, `User`) |
| API docs | Swagger (Swashbuckle) |
| Front end | HTML, CSS and vanilla JavaScript in `wwwroot` |
| Console client | .NET console app (`Client`) |

## Solution structure

```
ServerClient.slnx
├── Sever/                     Server
│   ├── Controllers/
│   │   ├── AdminController.cs   Admin account, quizzes, questions, results
│   │   └── UserController.cs    Player account, quiz list, joining a quiz
│   ├── QuestionsGame.cs         SignalR hub: quiz groups, questions, answers, ranking
│   ├── Services/JwtTokenService.cs
│   ├── Models/                  Request models
│   ├── Migrations/              EF Core migrations
│   ├── Quiz.cs, Question.cs, QuestionOption.cs, QuizGroup.cs,
│   │   QuizGroupMember.cs, QuizAnswer.cs   Data model
│   ├── MultiplayerGameDbContext.cs
│   ├── Program.cs
│   └── wwwroot/
│       ├── index.html, js/app.js      Player front end
│       ├── admin.html, js/admin.js    Admin panel
│       └── js/i18n.js                 English, Armenian, Russian
└── Client/                    Console client
```

## REST API

**Players** (`UserController`)

| Method | Route | Description |
| --- | --- | --- |
| POST | `/Register` | Create a player account |
| POST | `/Login` | Log in and receive a JWT |
| GET | `/Quizzes` | List quizzes (role `User`) |
| POST | `/JoinQuiz/{quizId}` | Register for a quiz (role `User`) |

**Admins** (`AdminController`, role `Admin` except register and login)

| Method | Route | Description |
| --- | --- | --- |
| GET | `/Admin/Register`, `/Admin/Login` | Admin account and token |
| GET | `/Admin/Quizzes` | Create a quiz |
| GET, PUT, DELETE | `/Admin/Quizzes/{quizId}` | Read, update or delete a quiz |
| POST | `/Admin/Quizzes/{quizId}/Questions` | Add a question |
| PUT, DELETE | `/Admin/Questions/{questionId}` | Update or delete a question |
| GET | `/Admin/quizzes/{quizId}/results` | Results of a quiz |

## SignalR hub

The hub is mapped at `/QuestionsGame`. The JWT is sent as the `access_token` query parameter.

**Client to server:** `JoinGroup(quizId)`, `RequestQuestion()`, `SendAndCheckAnswer(answer)`, `RequestQuestionForWinners()`

**Server to client:** `JoinGroupSuccessful`, `JoinGroupFailed`, `QuizNotStarted`, `PlayersUpdated`, `ReceiveQuestion`, `WaitingForOthers`, `ShowScore`, `QuestionError`, `Warning`, `QuizCompleted`, `NewGameStartedForWinners`

## Design notes

- Dates are stored as UTC. The front end converts them to the viewer's time zone.
- Live group state (players, scores in progress) is kept in memory. The quiz, questions and answers are stored in the database, and each answer is saved with its correctness and timeout flag.

Thank You.
