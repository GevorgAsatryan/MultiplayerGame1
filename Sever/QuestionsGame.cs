using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sever;
using System.ComponentModel;
using System.Text.Json;
using System.Timers;

namespace Sever
{
    public class QuestionsGame : Hub
    {
        private static readonly object Lock = new object();

        private readonly MultiplayerDbContext _context;

        public QuestionsGame(MultiplayerDbContext context)
        {
            _context = context;
        }
        public Random Random = new Random();
        public static List<Player> userData = new List<Player>();
        public static Dictionary<string, Players> groups = new Dictionary<string, Players>();
        private string GameDetails = @"C:\Users\Admin\Desktop\QuizGame\Game.txt";
        private string JsonString = "";
        public async Task CleanUserData(Player user)
        {
            if (user == null || user.GroupName == null || !groups.TryGetValue(user.GroupName, out var group)) { if (user != null) { user.Score = 0; user.CurrentQuestion = 0; user.Answers.Clear(); user.HasPair = false; user.IsLost = false; user.IsWon = false; user.GroupName = null; } return; }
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
                    groups.Remove(groupName);
                }
            }
        }

        public async Task StartAgain(Player user)
        {
            var currentUser = userData.First(userD => userD.Username == user.Username);
            await CleanUserData(currentUser);
            await FindPair(currentUser);
        }
        public void PrintData()
        {
            JsonString = JsonSerializer.Serialize(groups);
            try { File.AppendAllText(GameDetails, JsonString + Environment.NewLine + Environment.NewLine); } catch { }
        }
        public async Task<bool> RegisterUser(Player user)
        {

            lock (Lock)
            {
                Player? currentUser = null;

                currentUser = userData.FirstOrDefault(userD => userD.Username == user.Username);

                if (currentUser == null)
                {
                    user.ConnectionID = Context.ConnectionId;
                    userData.Add(user);
                    PrintData();
                    currentUser = userData.FirstOrDefault(userD => userD.Username == user.Username);
                    FindPair(currentUser).GetAwaiter().GetResult();
                    return true;
                }
                else
                {
                    Clients.Caller.SendAsync("UserWarning", "User already exists.");
                    return false;
                }
            }

        }


        public async Task<bool> FindPair(Player? currentUser)
        {
            string? groupName = null;

            await Clients.Caller.SendAsync("PairLookUp", "Looking for pair.");

            if (currentUser == null)
            {
                return false;
            }
            if (currentUser.HasPair == true)
            {
                return false;
            }


            if (currentUser.HasPair == false)
            {
                var pair = userData.FirstOrDefault(player => player != currentUser && !player.HasPair);

                if (pair != null)
                {
                    groupName = currentUser.Username + pair.Username;
                    currentUser.GroupName = groupName;
                    groups.Add(groupName, new Players(currentUser, pair));
                    PrintData();
                    currentUser.HasPair = true;
                    pair.HasPair = true;
                    pair.GroupName = groupName;
                }

                if (currentUser.GroupName != null && groups.TryGetValue(currentUser.GroupName, out var players))
                {
                    await Clients.Client(players.Player1.ConnectionID).SendAsync("PairFound", $"Your pair is {players.Player2.Username}");
                    
                    PrintData();
                    await RequestQuestion(players.Player1);

                    await Clients.Client(players.Player2.ConnectionID).SendAsync("PairFound", $"Your pair is {players.Player1.Username}");
                   
                    PrintData();
                    await RequestQuestion(players.Player2);

                    return true;
                }
            }

            return false;
        }
        public async Task<bool> RequestQuestion(Player user)
        {
            if (user == null)
            {
                await Clients.Caller.SendAsync("Warning", "User not found.");
                return false;
            }
            else
            {
                var questions = await _context.Questions.Include(q => q.Options).ToListAsync();

                if (user.Answers.Count < questions.Count)
                {
                    var unansweredQuestions = questions.Where(q => !user.Answers.ContainsKey(q.Id)).ToList();

                    if (unansweredQuestions.Count > 0)
                    {
                        int index = Random.Next(0, unansweredQuestions.Count);

                        var question = unansweredQuestions[index];

                        await Clients.Client(user.ConnectionID).SendAsync("ShowQuestion", question.Text, question.Options.Select(o => o.Text).ToList(), question.Time);
                        
                        user.CurrentQuestion = question.Id;
                    }
                }
            }

            return true;
        }

        public async Task<bool> SendAndCheckAnswer(Player user, string answer)
        {
            if (answer == null || user == null)
            {
                return false;
            }

            var currentUser = userData.First(userD => userD.Username == user.Username);

            var question = await _context.Questions.FirstOrDefaultAsync(q => q.Id == currentUser.CurrentQuestion);

            if (question == null)
            {
                return false;
            }

            var correctAnswer = question.Correct;

            if (correctAnswer.Equals(answer, StringComparison.InvariantCultureIgnoreCase))
            {
                currentUser.Score++;

                currentUser.Answers.Add(currentUser.CurrentQuestion, answer);

                await Clients.Caller.SendAsync("ShowScore", true, currentUser.Score);

                var isCompared = await CompareUsers(currentUser.GroupName);

                if (isCompared && currentUser.HasFinished == false)
                {
                    PrintData();
                    await RequestQuestion(currentUser);
                }

                return true;
            }
            else
            {
                var group = groups[currentUser.GroupName!];
                var opponent = group.Player1.Username == currentUser.Username ? group.Player2 : group.Player1;

                currentUser.IsLost = true;
                await Clients.Caller.SendAsync("ShowScore", false, currentUser.Score);
                await Clients.Caller.SendAsync("GameFinished", "You Lost");

                if (!opponent.HasFinished)
                {
                    opponent.IsWon = true;
                    await Clients.Client(opponent.ConnectionID).SendAsync("WhoWon", "You Won");
                }

                return false;
            }
        }
        public async Task<bool> CompareUsers(string? groupName)
        {
            if (groupName != null)
            {
                var containsGroup = groups.ContainsKey(groupName);

                if (containsGroup)
                {
                    if (!groups[groupName].Player1.HasFinished)
                    {
                        if (await Compare(groups[groupName].Player1, groups[groupName].Player2))
                        {
                            return true;
                        }
                    }
                    if (!groups[groupName].Player2.HasFinished)
                    {

                        if (await Compare(groups[groupName].Player2, groups[groupName].Player1))
                        {
                            return true;
                        }
                    }

                    return true;
                }
            }
            return false;
        }

        public async Task<bool> Compare(Player player1, Player player2)
        {
            if (player1.Answers.Count == await _context.Questions.CountAsync() && !player2.HasFinished)
            {
                player1.IsWon = true;
                player2.IsLost = true;
                await Clients.Client(player1.ConnectionID).SendAsync("WhoWon", "You Won");
                await Clients.Client(player2.ConnectionID).SendAsync("GameFinished", "You Lost");
                return true;
            }
            return false;
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var user = userData.FirstOrDefault(u => u.ConnectionID == Context.ConnectionId);
            if (user != null)
            {
                userData.Remove(user);
                if (user.GroupName != null && groups.TryGetValue(user.GroupName, out var group))
                {
                    var other = group.Player1 == user ? group.Player2 : group.Player1;
                    groups.Remove(user.GroupName);
                    if (!other.HasFinished)
                    {
                        await Clients.Client(other.ConnectionID).SendAsync("WhoWon", "Your opponent left. You Won");
                    }
                }
            }
            await base.OnDisconnectedAsync(exception);
        }

    }
}
