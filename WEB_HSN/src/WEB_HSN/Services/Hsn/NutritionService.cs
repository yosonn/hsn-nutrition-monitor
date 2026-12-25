using WEB_HSN.Models.Hsn;

namespace WEB_HSN.Services.Hsn
{
    public class NutritionService
    {
        private List<MealRecord> _meals = new();

        public NutritionService() { }

        public List<MealRecord> GetAllMeals() =>  _meals;

        public MealRecord GetMealById(int id) => _meals.FirstOrDefault(m => m.Id == id) ?? new MealRecord();

        public void AddMeal(MealRecord meal)
        {
            meal.Id = _meals.Any() ? _meals.Max(m => m.Id) + 1 : 1;
            _meals.Add(meal);
        }

        public void DeleteMeal(int id)
        {
            var mealToRemove = _meals.FirstOrDefault(m => m.Id == id);
            if (mealToRemove != null)
            {
                _meals.Remove(mealToRemove);
            }
        }

        public void UpdateMeal(MealRecord updatedMeal)
        {
            var existingMeal = _meals.FirstOrDefault(m => m.Id == updatedMeal.Id);
            if (existingMeal != null)
            {
                existingMeal.Name = updatedMeal.Name;
                existingMeal.MealType = updatedMeal.MealType;
                existingMeal.Calories = updatedMeal.Calories;
                existingMeal.Protein = updatedMeal.Protein;
                existingMeal.Carbs = updatedMeal.Carbs;
                existingMeal.Fat = updatedMeal.Fat;
                existingMeal.Ingredients = updatedMeal.Ingredients;
                existingMeal.Notes = updatedMeal.Notes;
            }
        }
    }
}
