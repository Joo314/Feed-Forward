// The meal shape used by MealCard and Checkout, from a GET /meals item.
export function toMealCard(meal) {
  return {
    id: meal.id,
    restaurantId: meal.restaurantId,
    name: meal.name,
    description: meal.description,
    image: meal.imageUrl,
    price: meal.discountedPrice,
    oldPrice: meal.originalPrice,
    restaurant: meal.restaurantName,
    area: meal.restaurantAddress,
    time: meal.pickupUntil,
    category: "Meals",
    quantityAvailable: meal.quantityAvailable
  };
}
