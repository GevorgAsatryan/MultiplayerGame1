namespace Sever
{
    public class Question
    {
        public int Id { get; set; }

        public string Text { get; set; } = string.Empty;

        public string Correct { get; set; } = string.Empty;

        public int Time { get; set; }

        public virtual ICollection<QuestionOption> Options { get; set; }
            = new List<QuestionOption>();
    }
}
