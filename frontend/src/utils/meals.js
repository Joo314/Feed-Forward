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

// Meals that can cover the whole request from one listing, cheapest first, then the one ending soonest.
export function findMatches(meals, { budget, count, area }) {
  const place = area.trim().toLowerCase();
  return meals
    .filter(m => m.quantityAvailable >= count && m.discountedPrice * count <= budget
      && (!place || `${m.restaurantAddress} ${m.restaurantName}`.toLowerCase().includes(place)))
    .sort((a, b) => a.discountedPrice - b.discountedPrice || new Date(a.pickupUntil) - new Date(b.pickupUntil));
}
