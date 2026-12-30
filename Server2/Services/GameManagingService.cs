using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Collections.Concurrent;

namespace Server2.Services
{
    public class GameManagingService
    {
        private static readonly object Lock = new object();

        private const int Seconds = 15;
        private const int RevealDelay = 1600;

        private readonly IHubContext<QuizGameHub> _hubContext;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ConcurrentDictionary<string, System.Timers.Timer> _timers = new();
        public GameManagingService(IHubContext<QuizGameHub> hubContext, IServiceScopeFactory scopeFactory)
        {
            _hubContext = hubContext;
            _scopeFactory = scopeFactory;
        }
        public Random Random = new Random();
        public static List<Player> UserData = new List<Player>();
        public static Dictionary<string, PlayersGroup> _groups = new Dictionary<string, PlayersGroup>();
        private string GameDetails = @"C:\Users\Admin\Desktop\QuizGame\Game.txt";
        private string JsonString = "";

        public void StartTimer(string groupName, int seconds, Func<Task> checkAnswer)
        {
            StopTimer(groupName);

            var timer = new System.Timers.Timer(seconds * 1000);
            timer.AutoReset = false;

            timer.Elapsed += async (sender, e) =>
            {
                try
                {
                    StopTimer(groupName);
                    await checkAnswer();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Something went wrong: {ex.Message}");
                }
            };

            _timers[groupName] = timer;
            timer.Start();
        }

        public void StopTimer(string groupName)
        {
            if (_timers.TryRemove(groupName, out var timer))
            {
                timer.Stop();
                timer.Dispose();
            }
        }

        public async Task CleanUserData(Player user)
        {
            if (user == null || user.GroupName == null || !_groups.TryGetValue(user.GroupName, out var group))
            {
                if (user != null)
                {
                    user.Score = 0;
                    user.CurrentQuestion = 0;
                    user.Answers.Clear();
                    user.HasPair = false;
                    user.IsLost = false;
                    user.IsWon = false;
                    user.GroupName = null;
                }

                return;
            }

            string groupName = user.GroupName;

            if (user != null)
            {
                user.Score = 0;
                user.CurrentQuestion = 0;
                user.Answers.Clear();
                user.HasPair = false;
                user.IsLost = false;
                user.IsWon = false;
                if (group.Player1.Username == user.Username)
                {
                    group.Player1.GroupName = null;
                }
                else
                {
                    group.Player2.GroupName = null;
                }
                if (group.Player1.GroupName == null && group.Player2.GroupName == null)
                {
                    _groups.Remove(groupName);
                    StopTimer(groupName);
                }
            }
        }

        public async Task StartAgain(Player user)
        {
            Player? currentUser = null;
            lock (Lock)
            {
                currentUser = UserData.FirstOrDefault(userD => userD.Username == user.Username);
            }

            if (currentUser == null)
            {
                return;
            }

            await CleanUserData(currentUser);
            await FindPair(currentUser);
        }
        public void PrintData()
        {
            try
            {
                JsonString = JsonSerializer.Serialize(_groups);
                File.AppendAllText(GameDetails, JsonString + Environment.NewLine + Environment.NewLine);
            }
            catch (Exception)
            {

            }
        }
        public async Task<bool> RegisterUser(Player user, string connectionId)
        {
            Player? currentUser = null;
            bool isNewUser = false;

            lock (Lock)
            {
                currentUser = UserData.FirstOrDefault(userD => userD.Username == user.Username);

                if (currentUser == null)
                {
                    user.ConnectionID = connectionId;
                    UserData.Add(user);
                    currentUser = user;
                    isNewUser = true;
                }
            }

            if (!isNewUser)
            {
                await _hubContext.Clients.Client(connectionId).SendAsync("UserWarning", "User already exists.");
                return false;
            }

            PrintData();
            await FindPair(currentUser);
            return true;
        }


        public async Task<bool> FindPair(Player currentUser)
        {
            string? groupName = null;
            PlayersGroup? players = null;

            if (currentUser == null)
            {
                return false;
            }

            await _hubContext.Clients.Client(currentUser.ConnectionID).SendAsync("PairLookUp", "Looking for pair.");

            if (currentUser.HasPair == true)
            {
                return false;
            }

            lock (Lock)
            {
                if (currentUser.HasPair == false)
                {
                    var pair = UserData.FirstOrDefault(player => player != currentUser && !player.HasPair);

                    if (pair != null)
                    {
                        groupName = currentUser.Username + "-" + pair.Username;
                        currentUser.GroupName = groupName;
                        pair.GroupName = groupName;
                        currentUser.HasPair = true;
                        pair.HasPair = true;

                        players = new PlayersGroup(currentUser, pair);
                        _groups[groupName] = players;
                    }
                }
            }

            if (players != null && groupName != null)
            {
                await _hubContext.Groups.AddToGroupAsync(players.Player1.ConnectionID, groupName);
                await _hubContext.Groups.AddToGroupAsync(players.Player2.ConnectionID, groupName);

                PrintData();

                await _hubContext.Clients.Client(players.Player1.ConnectionID).SendAsync("PairFound", $"Your pair is {players.Player2.Username}");
                PrintData();

                await _hubContext.Clients.Client(players.Player2.ConnectionID).SendAsync("PairFound", $"Your pair is {players.Player1.Username}");
                PrintData();

                await RequestQuestion(groupName);

                return true;
            }

            return false;
        }

        private async Task<Question?> GetNewQuestion(string groupName)
        {
            if (groupName == null)
            {
                return null;
            }

            if (!_groups.TryGetValue(groupName, out var group))
            {
                return null;
            }
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<MultiplayerDbContext>();

            var answeredQuestionIds = group.AnsweredQuestions.Keys.ToList();


            var question =  await context.Questions
                .AsNoTracking()
                .Where(q => !answeredQuestionIds.Contains(q.Id))
                .Include(q => q.Options.OrderBy(o => o.Id))
                .OrderBy(q => q.Id)
                .FirstOrDefaultAsync();

            if (question == null)
            {
                return null;
            }

            group.AnsweredQuestions.Add(question.Id, question);

            return question;
        }

        private async Task<Question?> GetCurrentQuestion(string groupName)
        {
            if (groupName == null)
            {
                return null;
            }

            if (!_groups.TryGetValue(groupName, out var group))
            {
                return null;
            }

            return group.AnsweredQuestions.Values.Last();
        }

        public async Task<bool> RequestQuestion(string groupName)
        {
            if (groupName == null)
            {
                return false;
            }

            if (!_groups.TryGetValue(groupName, out var group))
            {
                return false;
            }

            var question = await GetNewQuestion(groupName);

            if (group.IsFinished || group.IsQuestionActive)
            {
                return false;
            }

            if (question == null)
            {
                await FinishGameByScore(groupName);
                return false;
            }

            int seconds = question.Time > 0 ? question.Time : Seconds;

            group.Player1.CurrentQuestion = question.Id;
            group.Player2.CurrentQuestion = question.Id;
            group.QuestionIndex++;
            group.IsQuestionActive = true;

            StartTimer(groupName, seconds, async () =>
            {
                await CheckAnswer(groupName, question);
            });

            await _hubContext.Clients.Group(groupName).SendAsync("ShowQuestion", question.Text, question.Options.Select(o => o.Text).ToList(), seconds);


            return true;
        }

        public async Task<bool> SendAnswer(Player user, string answer, string connectionId)
        {
            if (user == null || answer == null)
            {
                return false;
            }

            Player? currentUser = null;
            lock (Lock)
            {
                currentUser = UserData.FirstOrDefault(u => u.ConnectionID == connectionId);
            }

            if (currentUser == null || currentUser.GroupName == null)
            {
                return false;
            }

            if (!_groups.TryGetValue(currentUser.GroupName, out var group))
            {
                return false;
            }

            var question = await GetCurrentQuestion(currentUser.GroupName);
            

            lock (Lock)
            {
                if (group.IsFinished || !group.IsQuestionActive)
                {
                    return false;
                }

                if (currentUser.Answers.ContainsKey(currentUser.CurrentQuestion))
                {
                    return false;
                }

                currentUser.Answers.Add(currentUser.CurrentQuestion, answer.Trim());

                currentUser.HasAnsweredCurrentQuestion = true;
                
            }
            if (group.Player1.HasAnsweredCurrentQuestion == true && group.Player2.HasAnsweredCurrentQuestion == true)
            {
                await CheckAnswer(currentUser.GroupName, question);
            }
            return true;
        }

        public async Task<bool> CheckAnswer(string groupName, Question? question)
        {
            if (groupName == null || question == null)
            {
                return false;
            }

            if (!_groups.TryGetValue(groupName, out var group))
            {
                return false;
            }

            if (group.Player1.HasFinished || group.Player2.HasFinished)
            {
                return false;
            }

            lock (Lock)
            {
                if (group.IsFinished || !group.IsQuestionActive)
                {
                    return false;
                }

                group.IsQuestionActive = false;
            }

            var player1 = group.Player1;
            var player2 = group.Player2;

            string? answer1 = player1.Answers.GetValueOrDefault(question.Id);
            bool player1Correct = string.Equals(answer1, question.Correct.Trim(), StringComparison.OrdinalIgnoreCase);

            string? answer2 = player2.Answers.GetValueOrDefault(question.Id);
            bool player2Correct = string.Equals(answer2, question.Correct.Trim(), StringComparison.OrdinalIgnoreCase);

            if (player1Correct)
            {
                player1.Score++;
            }

            if (player2Correct)
            {
                player2.Score++;
            }

            player1.HasAnsweredCurrentQuestion = false;
            player2.HasAnsweredCurrentQuestion = false;

            await _hubContext.Clients.Client(player1.ConnectionID).SendAsync("ShowScore", player1Correct, player1.Score);

            await _hubContext.Clients.Client(player2.ConnectionID).SendAsync("ShowScore", player2Correct, player2.Score);

            if (player1Correct && player2Correct)
            {
                StopTimer(groupName);

                await Task.Delay(RevealDelay);

                await RequestQuestion(groupName);
            }
            else
            {
                await FinishGame(groupName, player1Correct, player2Correct);
            }
            return true;
        }

        private async Task FinishGame(string groupName, bool player1Correct, bool player2Correct)
        {
            if (!_groups.TryGetValue(groupName, out var group))
            {
                return;
            }

            group.IsFinished = true;
            group.IsQuestionActive = false;

            var player1 = group.Player1;
            var player2 = group.Player2;

            if (!player1Correct && !player2Correct)
            {
                player1.IsLost = true;
                player2.IsLost = true;

                await _hubContext.Clients.Group(groupName).SendAsync("GameFinished", "Draw");
            }
            else if (!player1Correct)
            {
                player1.IsLost = true;
                player2.IsWon = true;

                await _hubContext.Clients.Client(player1.ConnectionID).SendAsync("GameFinished", "You Lost");

                await _hubContext.Clients.Client(player2.ConnectionID).SendAsync("WhoWon", "You Won");
            }
            else if (!player2Correct)
            {
                player2.IsLost = true;
                player1.IsWon = true;

                await _hubContext.Clients.Client(player2.ConnectionID).SendAsync("GameFinished", "You Lost");

                await _hubContext.Clients.Client(player1.ConnectionID).SendAsync("WhoWon", "You Won");
            }

            await CleanGroup(groupName, group);
        }

        private async Task FinishGameByScore(string groupName)
        {
            if (!_groups.TryGetValue(groupName, out var group) || groupName == null)
            {
                return;
            }

            group.IsFinished = true;
            group.IsQuestionActive = false;

            var player1 = group.Player1;
            var player2 = group.Player2;

            if (player1.Score == player2.Score)
            {
                player1.IsLost = true;
                player2.IsLost = true;

                await _hubContext.Clients.Group(groupName).SendAsync("GameFinished", "Draw");
            }
            else if (player1.Score > player2.Score)
            {
                player2.IsLost = true;
                player1.IsWon = true;

                await _hubContext.Clients.Client(player2.ConnectionID).SendAsync("GameFinished", "You Lost");

                await _hubContext.Clients.Client(player1.ConnectionID).SendAsync("WhoWon", "You Won");
            }
            else
            {
                player1.IsLost = true;
                player2.IsWon = true;

                await _hubContext.Clients.Client(player1.ConnectionID).SendAsync("GameFinished", "You Lost");

                await _hubContext.Clients.Client(player2.ConnectionID).SendAsync("WhoWon", "You Won");
            }

            await CleanGroup(groupName, group);
        }

        public async Task DisconnectUser(string connectionId)
        {
            Player? user = null;
            lock (Lock)
            {
                user = UserData.FirstOrDefault(u => u.ConnectionID == connectionId);

                if (user != null)
                {
                    UserData.Remove(user);
                }
            }

            if (user == null)
            {
                return;
            }

            if (user.GroupName != null && _groups.TryGetValue(user.GroupName, out var group) && !group.IsFinished)
            {
                var opponent = group.Player1 == user ? group.Player2 : group.Player1;
                string groupName = user.GroupName;

                group.IsFinished = true;
                group.IsQuestionActive = false;
                opponent.IsWon = true;

                await _hubContext.Clients.Client(opponent.ConnectionID).SendAsync("WhoWon", "Your opponent left. You Won");

                await CleanGroup(groupName, group);
            }
        }

        private async Task CleanGroup(string groupName, PlayersGroup group)
        {
            var player1 = group.Player1;
            var player2 = group.Player2;

            StopTimer(groupName);

            await CleanUserData(player1);
            await CleanUserData(player2);

            player1.HasPair = true;
            player2.HasPair = true;

            try
            {
                await _hubContext.Groups.RemoveFromGroupAsync(player1.ConnectionID, groupName);
                await _hubContext.Groups.RemoveFromGroupAsync(player2.ConnectionID, groupName);
            }
            catch (Exception)
            {

            }

            group.QuestionTimer?.Stop();
            group.QuestionTimer?.Dispose();
            group.QuestionTimer = null;
        }
    }
}
