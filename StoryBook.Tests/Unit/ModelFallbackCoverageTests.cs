using StoryBook.Models;
using StoryBook.Services;

namespace StoryBook.Tests.Unit;

public sealed class ModelFallbackCoverageTests
{
    [Fact]
    public void Bilingual_text_models_fall_back_to_english_when_traditional_chinese_is_blank()
    {
        AquariumText aquarium = new() { ZhTW = "", En = "Aquarium English" };
        QuizText quiz = new() { ZhTW = "", En = " Quiz English " };

        Assert.Equal("Aquarium English", aquarium.Get(LanguageCode.ZhTW));
        Assert.Equal("Aquarium English", aquarium.Get("en"));
        Assert.Equal("Quiz English", quiz.Get(LanguageCode.ZhTW));
        Assert.Equal("Quiz English", quiz.Get("en"));
    }

    [Fact]
    public void Source_status_models_expose_labels_and_friendly_message_fallbacks()
    {
        PassportSourceStatus passport = new()
        {
            Source = ExplorationSourceType.Dinosaurs,
            FriendlyMessageZhTW = "",
            FriendlyMessageEn = "Passport English"
        };
        JourneySourceStatus journeyWithoutMessage = new()
        {
            Source = ExplorationSourceType.Aquarium
        };
        JourneySourceStatus journeyWithMessage = new()
        {
            Source = ExplorationSourceType.Aquarium,
            FriendlyMessage = new JourneyText { ZhTW = "旅程訊息", En = "" }
        };
        ExplorationSourceStatus exploration = new()
        {
            Source = ExplorationSourceType.Aquarium,
            FriendlyMessageZhTW = "",
            FriendlyMessageEn = "Explore English"
        };
        ComparisonSourceStatus comparison = new()
        {
            Source = ExplorationSourceType.Dinosaurs,
            FriendlyMessageZhTW = "",
            FriendlyMessageEn = "Compare English"
        };
        QuizSourceStatus quiz = new()
        {
            Source = ExplorationSourceType.Aquarium,
            FriendlyMessageZhTW = "",
            FriendlyMessageEn = "Quiz English"
        };

        Assert.Equal("dinosaurs", passport.Source.GetRoutePrefix());
        Assert.Equal("恐龍", passport.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Passport English", passport.GetFriendlyMessage(LanguageCode.ZhTW));
        Assert.Equal("水族館", journeyWithoutMessage.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, journeyWithoutMessage.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal("旅程訊息", journeyWithMessage.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal("Explore English", exploration.GetFriendlyMessage(LanguageCode.ZhTW));
        Assert.Equal("Explore English", exploration.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal(
            "探索中文",
            new ExplorationSourceStatus { FriendlyMessageZhTW = "探索中文", FriendlyMessageEn = "" }.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal("Compare English", comparison.GetFriendlyMessage(LanguageCode.ZhTW));
        Assert.Equal("Compare English", comparison.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal(
            "比較中文",
            new ComparisonSourceStatus { FriendlyMessageZhTW = "比較中文", FriendlyMessageEn = "" }.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal("aquarium", quiz.SourceCode);
        Assert.Equal("Quiz English", quiz.GetFriendlyMessage(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, new PassportSourceStatus().GetFriendlyMessage(LanguageCode.En));
        Assert.Equal(string.Empty, new ExplorationSourceStatus().GetFriendlyMessage(LanguageCode.En));
        Assert.Equal(string.Empty, new ComparisonSourceStatus().GetFriendlyMessage(LanguageCode.En));
        Assert.Equal(string.Empty, new QuizSourceStatus().GetFriendlyMessage(LanguageCode.En));
    }

    [Fact]
    public void Exploration_and_comparison_projection_helpers_fall_back_without_blank_text()
    {
        ExplorationFacetGroup group = new()
        {
            LabelZhTW = "",
            LabelEn = "Facet group"
        };
        ExplorationFacetValue value = new()
        {
            LabelZhTW = "",
            LabelEn = "Facet value"
        };
        ExplorationItem item = new()
        {
            SourceLabelZhTW = "",
            SourceLabelEn = "Source",
            NameZhTW = "",
            NameEn = "Name",
            SummaryZhTW = "",
            SummaryEn = "Summary",
            ImageAltTextZhTW = "",
            ImageAltTextEn = "Alt"
        };
        ComparisonCandidate candidate = new()
        {
            ImageAltTextZhTW = "",
            ImageAltTextEn = "Compare alt",
            FieldValues = new Dictionary<string, ComparisonFieldValue>(StringComparer.Ordinal)
            {
                ["known"] = new() { TextZhTW = "", TextEn = "Known value" }
            }
        };
        ComparisonFieldValue fieldValue = new()
        {
            TextZhTW = "",
            TextEn = "Field English"
        };
        ComparisonFieldDefinition definition = new()
        {
            LabelZhTW = "",
            LabelEn = "Definition English",
            NotApplicableTextZhTW = "",
            NotApplicableTextEn = "N/A English"
        };

        Assert.Equal("Facet group", group.GetLabel(LanguageCode.ZhTW));
        Assert.Equal("Facet group", group.GetLabel(LanguageCode.En));
        Assert.Equal("Facet value", value.GetLabel(LanguageCode.ZhTW));
        Assert.Equal("Facet value", value.GetLabel(LanguageCode.En));
        Assert.Equal("Source", item.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Name", item.GetName(LanguageCode.ZhTW));
        Assert.Equal("Summary", item.GetSummary(LanguageCode.ZhTW));
        Assert.Equal("Alt", item.GetImageAltText(LanguageCode.ZhTW));
        Assert.Equal("Compare alt", candidate.GetImageAltText(LanguageCode.ZhTW));
        Assert.Equal("Known value", candidate.GetFieldValue("known").GetText(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, candidate.GetFieldValue("missing").GetText(LanguageCode.ZhTW));
        Assert.Equal("Field English", fieldValue.GetText(LanguageCode.ZhTW));
        Assert.Equal("Definition English", definition.GetLabel(LanguageCode.ZhTW));
        Assert.Equal("N/A English", definition.GetNotApplicableText(LanguageCode.ZhTW));
        Assert.Equal("中文群組", new ExplorationFacetGroup { LabelZhTW = "中文群組", LabelEn = "" }.GetLabel(LanguageCode.En));
        Assert.Equal("中文值", new ExplorationFacetValue { LabelZhTW = "中文值", LabelEn = "" }.GetLabel(LanguageCode.En));
        Assert.Equal("中文名稱", new ExplorationItem { NameZhTW = "中文名稱", NameEn = "" }.GetName(LanguageCode.En));
        Assert.Equal(string.Empty, new ExplorationFacetGroup().GetLabel(LanguageCode.En));
        Assert.Equal(string.Empty, new ExplorationFacetGroup().GetLabel(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, new ExplorationFacetValue().GetLabel(LanguageCode.En));
        Assert.Equal(string.Empty, new ExplorationFacetValue().GetLabel(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, new ExplorationItem().GetImageAltText(LanguageCode.En));
        Assert.Equal(string.Empty, new ExplorationItem().GetImageAltText(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, new ComparisonCandidate().GetImageAltText(LanguageCode.En));
    }

    [Fact]
    public void Passport_quiz_and_journey_projection_helpers_cover_fallback_and_init_only_state()
    {
        PassportStoryItem passport = new()
        {
            SourceLabelZhTW = "",
            SourceLabelEn = "Passport source",
            NameZhTW = "",
            NameEn = "Passport name",
            SummaryZhTW = "",
            SummaryEn = "Passport summary",
            ImageAltTextZhTW = "",
            ImageAltTextEn = "Passport alt"
        };
        QuizQuestionView question = new()
        {
            PromptZhTW = "",
            PromptEn = "Prompt English",
            SourceLabelZhTW = "",
            SourceLabelEn = "Quiz source"
        };
        QuizAnswerOptionView option = new()
        {
            TextZhTW = "",
            TextEn = "Option English"
        };
        JourneyStoryItem journey = new()
        {
            SourceLabelZhTW = "",
            SourceLabelEn = "Journey source",
            NameZhTW = "",
            NameEn = "Journey name",
            SummaryZhTW = "",
            SummaryEn = "Journey summary",
            ImageAltTextZhTW = "",
            ImageAltTextEn = "Journey alt"
        };
        ComparisonSelectionState selection = new()
        {
            FirstCandidateId = "dinosaurs:one",
            SecondCandidateId = "aquarium:two",
            Status = "ready",
            Language = LanguageCode.En
        };
        JourneyDiagnosticSummary diagnostic = new()
        {
            ReasonCode = "invalid-reference",
            JourneySlug = "trail",
            SourceCode = "dinosaurs",
            ReferenceSlug = "missing-story",
            Count = 2
        };

        Assert.Equal("Passport source", passport.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Passport name", passport.GetName(LanguageCode.ZhTW));
        Assert.Equal("Passport summary", passport.GetSummary(LanguageCode.ZhTW));
        Assert.Equal("Passport alt", passport.GetImageAltText(LanguageCode.ZhTW));
        Assert.Equal("Quiz source", question.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Quiz source", question.GetSourceLabel(LanguageCode.En));
        Assert.Equal("Prompt English", question.GetPrompt(LanguageCode.ZhTW));
        Assert.Equal("Prompt English", question.GetPrompt(LanguageCode.En));
        Assert.Equal("Option English", option.GetText(LanguageCode.ZhTW));
        Assert.Equal("Journey source", journey.GetSourceLabel(LanguageCode.ZhTW));
        Assert.Equal("Journey name", journey.GetName(LanguageCode.ZhTW));
        Assert.Equal("Journey summary", journey.GetSummary(LanguageCode.ZhTW));
        Assert.Equal("Journey alt", journey.GetImageAltText(LanguageCode.ZhTW));
        Assert.Equal("中文護照訊息", new PassportSourceStatus { FriendlyMessageZhTW = "中文護照訊息", FriendlyMessageEn = "" }.GetFriendlyMessage(LanguageCode.En));
        Assert.Equal("中文題目", new QuizQuestionView { PromptZhTW = "中文題目", PromptEn = "" }.GetPrompt(LanguageCode.En));
        Assert.Equal(string.Empty, new PassportStoryItem().GetImageAltText(LanguageCode.En));
        Assert.Equal(string.Empty, new QuizQuestionView().GetPrompt(LanguageCode.En));
        Assert.Equal(string.Empty, new QuizQuestionView().GetPrompt(LanguageCode.ZhTW));
        Assert.Equal(string.Empty, new QuizAnswerOptionView().GetText(LanguageCode.En));
        Assert.Equal("dinosaurs:one", selection.FirstCandidateId);
        Assert.Equal("aquarium:two", selection.SecondCandidateId);
        Assert.Equal("ready", selection.Status);
        Assert.Equal(LanguageCode.En, selection.Language);
        Assert.Equal("invalid-reference", diagnostic.ReasonCode);
        Assert.Equal("missing-story", diagnostic.ReferenceSlug);
        Assert.Equal(2, diagnostic.Count);
    }

    [Fact]
    public void Snapshot_and_parser_helpers_cover_empty_source_status_edges()
    {
        QuizCatalogSnapshot quiz = new([], [], 0);
        PassportCatalogSnapshot passport = new([], [], []);
        ComparisonCatalogSnapshot comparison = new([], [], []);
        JourneyCatalogSnapshot journey = new([], [], []);
        QuizContentValidationResult validation = new([], [new QuizContentDiagnostic("reason", "question", "dinosaurs")], isCatalogUsable: true);

        Assert.False(quiz.HasAnyQuestion);
        Assert.False(quiz.HasAllSourcesFailed);
        Assert.False(passport.HasAnyStory);
        Assert.False(passport.HasAllSourcesFailed);
        Assert.False(comparison.HasEnoughCandidates);
        Assert.False(comparison.HasAllSourcesFailed);
        Assert.False(journey.HasAnyAvailableJourney);
        Assert.False(journey.HasAllSourcesFailed);
        Assert.False(validation.IsValid);
        Assert.Equal(1, validation.InvalidQuestionCount);
        Assert.True(new QuizContentValidationResult([], [], isCatalogUsable: true).IsValid);
        Assert.False(new QuizContentValidationResult([], [], isCatalogUsable: false).IsValid);
    }

    [Fact]
    public void Theme_metadata_and_quiz_difficulty_helpers_cover_fallbacks_and_codes()
    {
        ThemeModeMetadata metadata = new(
            "custom",
            "自訂",
            "",
            "中文說明",
            "",
            9,
            false);

        Assert.Equal("自訂", metadata.GetLabel("en"));
        Assert.Equal("中文說明", metadata.GetDescription("en"));
        Assert.Equal(9, metadata.SortOrder);
        Assert.False(metadata.IsDefault);

        Assert.True(QuizDifficultyParser.TryParse(" medium ", out QuizDifficulty medium));
        Assert.Equal(QuizDifficulty.Medium, medium);
        Assert.False(QuizDifficultyParser.TryParse(null, out QuizDifficulty fallback));
        Assert.Equal(QuizDifficulty.Easy, fallback);
        Assert.Equal("medium", QuizDifficulty.Medium.ToCode());
        Assert.Equal("easy", ((QuizDifficulty)99).ToCode());
        Assert.Equal(string.Empty, new PassportBadgeDefinition().GetLabel(LanguageCode.En));
        Assert.Equal(string.Empty, new PassportBadgeDefinition().GetDescription(LanguageCode.En));
    }
}
