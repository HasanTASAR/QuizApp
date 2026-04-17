using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizApp.Data;
using QuizApp.Models;

namespace QuizApp.Controllers
{
    public class QuizController : Controller
    {
        private readonly AppDbContext _context;

        public QuizController(AppDbContext context)
        {
            _context = context;
        }

        // 1. Quizlerin Listelendiği Sayfa (Index)
        public async Task<IActionResult> Index()
        {
            var quizzes = await _context.Quizzes.ToListAsync();
            return View(quizzes);
        }

        // 2. GET: Soru Görüntüleme (Geri tuşu hatasını engelleyen yapı)
        [HttpGet]
        public async Task<IActionResult> Play(int id, int? currentQuestionId, int correctAnswers = 0, int totalProcessed = 0)
        {
            Questions? question;

            if (currentQuestionId.HasValue)
            {
                // Bir sonraki soruya yönlendirildiysek o soruyu getir
                question = await _context.Questions
                    .Include(q => q.Answers)
                    .FirstOrDefaultAsync(q => q.QuestionId == currentQuestionId.Value);
            }
            else
            {
                // Quiz ilk kez başlıyorsa ilk soruyu bul ve tekrar yönlendir
                var quiz = await _context.Quizzes
                    .Include(q => q.Questions)
                    .FirstOrDefaultAsync(q => q.Id == id);

                if (quiz == null || !quiz.Questions.Any()) return RedirectToAction("Index");

                var firstQuestionId = quiz.Questions.OrderBy(q => q.QuestionId).First().QuestionId;
                return RedirectToAction("Play", new { id = id, currentQuestionId = firstQuestionId });
            }

            if (question == null) return NotFound();

            ViewBag.CorrectAnswers = correctAnswers;
            ViewBag.TotalProcessed = totalProcessed;

            return View(question);
        }

        // 3. POST: Cevap Kontrolü ve Yönlendirme
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Play(int questionId, int selectedAnswerId, int correctAnswers, int totalProcessed)
        {
            var currentQuestion = await _context.Questions
                .Include(q => q.Answers)
                .Include(q => q.Quiz)
                .ThenInclude(q => q.Questions)
                .FirstOrDefaultAsync(q => q.QuestionId == questionId);

            if (currentQuestion == null) return NotFound();

            // Cevap Doğruluğu Kontrolü
            var isCorrect = currentQuestion.Answers.Any(a => a.Id == selectedAnswerId && a.IsCorrect);
            if (isCorrect)
            {
                correctAnswers++;
            }

            totalProcessed++;
            var allQuestions = currentQuestion.Quiz.Questions.OrderBy(q => q.QuestionId).ToList();

            // Sırada soru varsa: Bir sonrakine GET yöntemiyle yönlendir
            if (totalProcessed < allQuestions.Count)
            {
                var nextQuestion = allQuestions[totalProcessed];
                return RedirectToAction("Play", new
                {
                    id = currentQuestion.Quiz.Id,
                    currentQuestionId = nextQuestion.QuestionId,
                    correctAnswers = correctAnswers,
                    totalProcessed = totalProcessed
                });
            }

            // Sorular bittiyse: Results sayfasına puanı gönder
            int finalScore = correctAnswers * 10;
            return RedirectToAction("Results", new { score = finalScore, totalQuestions = allQuestions.Count, correctAnswers = correctAnswers });
        }

        // 4. Sonuç Ekranı (Results)
        public IActionResult Results(int score, int totalQuestions, int correctAnswers)
        {
            ViewBag.Score = score;
            ViewBag.TotalQuestions = totalQuestions;
            ViewBag.CorrectAnswers = correctAnswers;

            double percentage = totalQuestions > 0 ? (double)correctAnswers / totalQuestions * 100 : 0;
            ViewBag.SuccessRate = Math.Round(percentage, 1);

            return View();
        }
    }
}