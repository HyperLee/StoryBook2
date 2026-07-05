using StoryBook.Models;
using StoryBook.Services;

namespace StoryBook.Tests.Unit;

public sealed class QuizContentValidationTests
{
    [Fact]
    public void ValidateCatalog_rejects_null_bad_version_and_missing_questions_root_shapes()
    {
        QuizContentValidator validator = new();

        Assert.False(validator.ValidateCatalog(null).IsCatalogUsable);
        Assert.Contains(validator.ValidateCatalog(null).Diagnostics, diagnostic => diagnostic.ReasonCode == "catalog-null");
        Assert.False(validator.ValidateCatalog(new QuizCatalog { Version = 2, Questions = [] }).IsCatalogUsable);
        Assert.Contains(
            validator.ValidateCatalog(new QuizCatalog { Version = 1, Questions = null! }).Diagnostics,
            diagnostic => diagnostic.ReasonCode == "catalog-questions-null");
    }

    [Fact]
    public void ValidateCatalog_filters_invalid_question_shapes_and_reports_reason_codes()
    {
        QuizQuestion valid = CreateValidQuestion("valid-dino", "dinosaurs");
        QuizQuestion invalidId = CreateValidQuestion("Invalid Id", "dinosaurs");
        QuizQuestion duplicateId = CreateValidQuestion("valid-dino", "dinosaurs");
        QuizQuestion invalidSource = CreateValidQuestion("invalid-source", "space");
        QuizQuestion invalidDifficulty = CreateValidQuestion("invalid-difficulty", "dinosaurs", difficulty: "hard");
        QuizQuestion missingText = CreateValidQuestion("missing-text", "dinosaurs", prompt: new QuizText { ZhTW = "", En = "" });
        QuizQuestion tooFewOptions = CreateValidQuestion("few-options", "dinosaurs", options: [CreateOption("one", 1)]);
        QuizQuestion missingCorrect = CreateValidQuestion("missing-correct", "dinosaurs", correctOptionId: "missing");
        QuizQuestion badReference = CreateValidQuestion(
            "bad-reference",
            "dinosaurs",
            relatedStories: [new QuizStoryReference { Source = "dinosaurs", Slug = "Not A Slug", SortOrder = 1 }]);
        QuizContentValidator validator = new();

        QuizContentValidationResult result = validator.ValidateCatalog(new QuizCatalog
        {
            Version = 1,
            Questions =
            [
                valid,
                invalidId,
                duplicateId,
                invalidSource,
                invalidDifficulty,
                missingText,
                tooFewOptions,
                missingCorrect,
                badReference
            ]
        });

        QuizQuestion remaining = Assert.Single(result.ValidQuestions);
        Assert.Equal("valid-dino", remaining.Id);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-id-format");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-id-duplicate");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-source");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-difficulty");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-prompt");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-option-count");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-correct-option");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-slug");
    }

    [Fact]
    public void ValidateCatalog_reports_minimum_total_and_source_counts_without_discarding_valid_questions()
    {
        QuizContentValidator validator = new();
        QuizCatalog catalog = new()
        {
            Version = 1,
            Questions =
            [
                CreateValidQuestion("dino-one", "dinosaurs"),
                CreateValidQuestion("aquarium-one", "aquarium")
            ]
        };

        QuizContentValidationResult result = validator.ValidateCatalog(catalog);

        Assert.Equal(2, result.ValidQuestions.Count);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "minimum-total");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "minimum-source-dinosaurs");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "minimum-source-aquarium");
    }

    [Fact]
    public void ValidateCatalog_reports_question_feedback_option_and_related_story_detail_reason_codes()
    {
        QuizQuestion badSortOrder = CreateValidQuestion("bad-sort-order", "dinosaurs", sortOrder: 0);
        QuizQuestion missingFeedback = CreateValidQuestion(
            "missing-feedback",
            "dinosaurs",
            correctFeedback: new QuizText { ZhTW = "", En = "" },
            incorrectFeedback: new QuizText { ZhTW = "", En = "" },
            explanation: new QuizText { ZhTW = "", En = "" });
        QuizQuestion badOptions = CreateValidQuestion(
            "bad-options",
            "dinosaurs",
            options:
            [
                CreateOption("Bad Option", 0, new QuizText { ZhTW = "", En = "" }),
                CreateOption("duplicate", 1),
                CreateOption("duplicate", 2)
            ],
            correctOptionId: "missing-correct");
        QuizQuestion missingRelatedStories = CreateValidQuestion("missing-related", "dinosaurs", relatedStories: []);
        QuizQuestion nullRelatedStories = CreateQuestionWithNullRelatedStories("null-related", "dinosaurs");
        QuizQuestion badRelatedStories = CreateValidQuestion(
            "bad-related",
            "dinosaurs",
            relatedStories:
            [
                new QuizStoryReference { Source = "space", Slug = "Bad Slug", SortOrder = 0 },
                new QuizStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 1 },
                new QuizStoryReference { Source = "dinosaurs", Slug = "triceratops", SortOrder = 2 }
            ]);
        QuizContentValidator validator = new();

        QuizContentValidationResult result = validator.ValidateCatalog(new QuizCatalog
        {
            Version = 1,
            Questions = [badSortOrder, missingFeedback, badOptions, missingRelatedStories, nullRelatedStories, badRelatedStories]
        });

        Assert.Empty(result.ValidQuestions);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-sort-order");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-correct-feedback");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-incorrect-feedback");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-explanation");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "option-id-format");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "option-sort-order");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "option-text");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "option-id-duplicate");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-correct-option");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-required");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-source");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-slug");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-sort-order");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-duplicate");
    }

    [Fact]
    public void ValidateCatalog_reports_null_and_whitespace_identifier_branches_without_throwing()
    {
        QuizQuestion question = new()
        {
            Id = null!,
            Source = null!,
            Difficulty = " easy ",
            SortOrder = 1,
            Prompt = new QuizText { ZhTW = "題目", En = "Question" },
            Options =
            [
                new QuizAnswerOption
                {
                    Id = null!,
                    SortOrder = 1,
                    Text = new QuizText { ZhTW = "一", En = "One" }
                },
                new QuizAnswerOption
                {
                    Id = "   ",
                    SortOrder = 2,
                    Text = new QuizText { ZhTW = "二", En = "Two" }
                }
            ],
            CorrectOptionId = null!,
            CorrectFeedback = new QuizText { ZhTW = "答對了", En = "Correct" },
            IncorrectFeedback = new QuizText { ZhTW = "再想想", En = "Try again" },
            Explanation = new QuizText { ZhTW = "解釋", En = "Explanation" },
            RelatedStories =
            [
                new QuizStoryReference
                {
                    Source = null!,
                    Slug = null!,
                    SortOrder = 1
                }
            ]
        };
        QuizContentValidator validator = new();

        QuizContentValidationResult result = validator.ValidateCatalog(new QuizCatalog
        {
            Version = 1,
            Questions = [question]
        });

        Assert.Empty(result.ValidQuestions);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-id-format");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-source");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "option-id-format");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "question-correct-option");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-source");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.ReasonCode == "related-story-slug");
    }

    [Fact]
    public void ValidateCatalog_does_not_report_minimum_diagnostics_when_source_counts_are_satisfied()
    {
        QuizContentValidator validator = new();
        QuizQuestion[] questions =
        [
            .. Enumerable.Range(1, 6).Select(index => CreateValidQuestion($"dino-{index}", "dinosaurs", sortOrder: index)),
            .. Enumerable.Range(1, 6).Select(index => CreateValidQuestion($"aqua-{index}", "aquarium", sortOrder: index))
        ];

        QuizContentValidationResult result = validator.ValidateCatalog(new QuizCatalog
        {
            Version = 1,
            Questions = questions
        });

        Assert.Equal(12, result.ValidQuestions.Count);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.ReasonCode.StartsWith("minimum-", StringComparison.Ordinal));
        Assert.True(result.IsValid);
    }

    private static QuizQuestion CreateValidQuestion(
        string id,
        string source,
        string difficulty = "easy",
        int sortOrder = 1,
        QuizText? prompt = null,
        IReadOnlyList<QuizAnswerOption>? options = null,
        string correctOptionId = "one",
        QuizText? correctFeedback = null,
        QuizText? incorrectFeedback = null,
        QuizText? explanation = null,
        IReadOnlyList<QuizStoryReference>? relatedStories = null)
    {
        return new QuizQuestion
        {
            Id = id,
            Source = source,
            Difficulty = difficulty,
            SortOrder = sortOrder,
            Prompt = prompt ?? new QuizText { ZhTW = "題目", En = "Question" },
            Options = options ??
                [
                    CreateOption("one", 1),
                    CreateOption("two", 2)
                ],
            CorrectOptionId = correctOptionId,
            CorrectFeedback = correctFeedback ?? new QuizText { ZhTW = "答對了", En = "Correct" },
            IncorrectFeedback = incorrectFeedback ?? new QuizText { ZhTW = "再想想", En = "Try again" },
            Explanation = explanation ?? new QuizText { ZhTW = "這是解釋。", En = "This is the explanation." },
            RelatedStories = relatedStories ??
                [
                    new QuizStoryReference
                    {
                        Source = source,
                        Slug = source == "aquarium" ? "clownfish" : "triceratops",
                        SortOrder = 1
                    }
                ]
        };
    }

    private static QuizAnswerOption CreateOption(string id, int sortOrder, QuizText? text = null)
    {
        return new QuizAnswerOption
        {
            Id = id,
            SortOrder = sortOrder,
            Text = text ?? new QuizText { ZhTW = $"選項 {id}", En = $"Option {id}" }
        };
    }

    private static QuizQuestion CreateQuestionWithNullRelatedStories(string id, string source)
    {
        return new QuizQuestion
        {
            Id = id,
            Source = source,
            Difficulty = "easy",
            SortOrder = 1,
            Prompt = new QuizText { ZhTW = "題目", En = "Question" },
            Options =
            [
                CreateOption("one", 1),
                CreateOption("two", 2)
            ],
            CorrectOptionId = "one",
            CorrectFeedback = new QuizText { ZhTW = "答對了", En = "Correct" },
            IncorrectFeedback = new QuizText { ZhTW = "再想想", En = "Try again" },
            Explanation = new QuizText { ZhTW = "這是解釋。", En = "This is the explanation." },
            RelatedStories = null!
        };
    }
}
