namespace Server2
{
    public class PlayersGroup
    {
        public Player Player1 { get; set; }
        public Player Player2 { get; set; }
        public System.Timers.Timer? QuestionTimer { get; set; }
        public int QuestionIndex { get; set; }
        public bool IsFinished { get; set; }
        public bool IsQuestionActive { get; set; }
        public Dictionary<int, Question> AnsweredQuestions { get; set; } = new Dictionary<int, Question>();
        public PlayersGroup(Player player1, Player player2)
        {
            Player1 = player1;
            Player2 = player2;
        }
    }
}
