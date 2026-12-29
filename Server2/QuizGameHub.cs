using Microsoft.AspNetCore.SignalR;
using Server2.Services;

namespace Server2
{
    public class QuizGameHub : Hub
    {
        private readonly GameManagingService _gameService;

        public QuizGameHub(GameManagingService gameService)
        {
            _gameService = gameService;
        }

        public async Task<bool> RegisterUser(Player user)
        {
            return await _gameService.RegisterUser(user, Context.ConnectionId);
        }

        public async Task StartAgain(Player user)
        {
            await _gameService.StartAgain(user);
        }

        public async Task<bool> SendAnswer(Player user, string answer)
        {
            return await _gameService.SendAnswer(user, answer, Context.ConnectionId);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            await _gameService.DisconnectUser(Context.ConnectionId);
            await base.OnDisconnectedAsync(exception);
        }
    }
}
