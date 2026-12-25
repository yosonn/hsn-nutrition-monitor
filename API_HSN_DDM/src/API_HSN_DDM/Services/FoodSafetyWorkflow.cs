using API_HSN_DDM.Contracts;
using HSN.FoodSafety;

namespace API_HSN_DDM.Services;

internal static class FoodSafetyWorkflow
{
    public static NutritionWorkflowResult Apply(NutritionWorkflowRequest request, NutritionWorkflowResult result)
    {
        if (request.AnalysisScope == "recipe")
            return FilterRecipe(request, result);

        var report = FoodSafetyReportText.Clean(result.ReportText);
        var conflicts = request.FoodConflicts ?? [];
        if (conflicts.Length == 0) return result with { ReportText = report };
        var lines = conflicts.Select(ConflictSentence).Distinct().ToArray();
        var top = conflicts[0];
        var mealName = LocalMealReport.Plain(top.MealName ?? "這餐");
        var food = LocalMealReport.Plain(top.Food);
        var subject = LocalMealReport.Plain(top.Subject);
        var reason = top.Kind switch
        {
            "allergy" => $"{mealName}可能含{subject}，請避開這道餐點。",
            "restriction" => $"{mealName}的{food}與「{subject}」設定衝突。",
            "medication" => $"{mealName}中的{food}可能與{subject}交互作用。",
            _ => $"{mealName}有{food}，請留意{subject}的飲食限制。"
        };
        var summary = $"{FoodSafetyMatcher.SeverityLabel(top.Severity)}｜{reason}";
        return result with
        {
            ReportText = "### 飲食衝突警示\n\n- " + string.Join("\n- ", lines) + "\n\n" + report,
            SummaryText = summary + result.NetIntakeSentence
        };
    }

    private static string ConflictSentence(FoodConflict alert)
    {
        var name = LocalMealReport.Plain(alert.MealName ?? "這餐");
        var meal = alert.LogId is > 0 && alert.RecordTime is { } time
            ? $"[{name}](/meal/{alert.LogId}/{time:yyyy-MM-dd})" : name;
        var level = FoodSafetyMatcher.SeverityLabel(alert.Severity);
        var source = FoodSafetyMatcher.IsSourceLink(alert.SourceUrl)
            ? $" [{LocalMealReport.Plain(alert.SourceTitle)}]({SafeLink(alert.SourceUrl)})" : "";
        return $"**{level}｜{meal}｜{LocalMealReport.Plain(alert.Food)} × {LocalMealReport.Plain(alert.Subject)}**。"
            + $" {LocalMealReport.Plain(alert.Impact)} {LocalMealReport.Plain(alert.Advice)}{source}";
    }

    private static string SafeLink(string value) => value.Replace("(", "%28").Replace(")", "%29");

    private static NutritionWorkflowResult FilterRecipe(NutritionWorkflowRequest request, NutritionWorkflowResult result)
    {
        var cards = result.RecipeCards.Where(card =>
            !FoodSafetyMatcher.RecipeHasConflict(request.ExcludedFoodTerms, card.Ingredients.Prepend(card.Title).Concat(card.Steps)))
            .ToArray();
        var timed = FoodSafetyMatcher.Check(request.RecipeNoticeRules.Where(rule => rule.Action == "timing"),
            request.RecipeRequestedFoods);
        var maintained = FoodSafetyMatcher.Check(request.RecipeNoticeRules.Where(rule => rule.Action == "maintain"),
            cards.SelectMany(card => card.Ingredients.Prepend(card.Title)));
        result = result with { RecipeCautions = timed.Concat(maintained).Take(16).ToArray() };
        if (request.ExcludedFoodTerms.Count == 0) return result;
        if (result.RecipeCards.Count == cards.Length && cards.Length > 0) return result;

        var note = cards.Length > 0
            ? "已依目前的用藥與飲食設定篩掉有衝突的餐點。"
            : "這次沒有符合目前飲食設定的食譜。";
        var report = string.Join("\n\n", cards.Select(card =>
            $"### {LocalMealReport.Plain(card.Title)}\n\n{string.Join("、", card.Ingredients.Select(LocalMealReport.Plain))}\n\n"
            + string.Join(" ", card.Steps.Select(LocalMealReport.Plain))));
        return result with
        {
            RecipeCards = cards, RecipeNote = note, ReportText = (report + "\n\n" + note).Trim(),
            SummaryText = cards.Length > 0 ? LocalMealReport.Plain(cards[0].Title) : note
        };
    }
}
