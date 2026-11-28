/// A second-level category. It always belongs to one parent [Category] and has no icon or kind
/// of its own (it takes both from the parent).
class Subcategory {
  final int id;
  final int parentId;
  final String name;

  /// Only expense subcategories have a flag. Null for the subcategories of an income category.
  final bool? mandatory;

  const Subcategory({
    required this.id,
    required this.parentId,
    required this.name,
    this.mandatory,
  });

  factory Subcategory.fromJson(Map<String, dynamic> json) => Subcategory(
    id: (json['id'] as num).toInt(),
    parentId: (json['parentId'] as num).toInt(),
    name: json['name'] as String,
    mandatory: json['mandatory'] as bool?,
  );
}

class Category {
  final int id;
  final String name;
  final String icon;
  final String kind;
  final bool? mandatory;
  final List<Subcategory> subcategories;

  const Category({
    required this.id,
    required this.name,
    required this.icon,
    required this.kind,
    this.mandatory,
    this.subcategories = const [],
  });

  factory Category.fromJson(Map<String, dynamic> json) => Category(
    id: (json['id'] as num).toInt(),
    name: json['name'] as String,
    icon: json['icon'] as String,
    kind: json['kind'] as String,
    mandatory: json['mandatory'] as bool?,
    // POST /categories answers without this list, GET /categories has it.
    subcategories: [
      for (final s in (json['subcategories'] as List<dynamic>? ?? const []))
        Subcategory.fromJson(s as Map<String, dynamic>),
    ],
  );
}
