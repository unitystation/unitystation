using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Logs;
using SecureStuff.Util;
using UnityEngine;
using UnityEngine.Events;

namespace SecureStuff
{
	public class OrderAttribute : BaseAttribute
	{
		public readonly int Order;

		public OrderAttribute(int order)
		{
			Order = order;
		}
	}

	public class BaseAttribute : Attribute
	{
	}

	/// <summary>
	/// Put this on Fields that Reference other objects, where you don't want funny scenarios where the map saver overwrites the networked state
	/// </summary>
	public class IsSyncedAttribute : BaseAttribute
	{
	}


	public struct MethodsAndAttributee<T> where T : BaseAttribute
	{
		public MethodInfo MethodInfo;
		public T Attribute;
	}

	public class SafeCanGrabFields : BaseAttribute
	{
	}

	public interface IAllowedReflection
	{
	}

	[System.Serializable]
	public class EventConnection
	{
		public MonoBehaviour TargetComponent;
		public string TargetFunction;

		public MonoBehaviour SourceComponent;
		public string SourceEvent;
	}

	public class SafeFieldInfo
	{
		public string Name;
		public Type Type;
		public object Value;

		// Reference to the actual FieldInfo to allow setting values
		private FieldInfo fieldInfo;
		private object target;

		public SafeFieldInfo(string name, Type type, object value, FieldInfo fieldInfo, object target)
		{
			Name = name;
			Type = type;
			Value = value;
			this.fieldInfo = fieldInfo;
			this.target = target;
		}

		/// <summary>
		/// Set the value of the field on the target object.
		/// </summary>
		/// <param name="newValue">The new value to set</param>
		public void SetValue(object newValue)
		{
			// this check makes sure that the type of the value is the same as the type of the field,
			// so no one can replace it with another naught object
			if (fieldInfo != null && newValue.GetType() == fieldInfo.FieldType)
			{
				fieldInfo.SetValue(target, newValue);
				Value = newValue;
			}
		}
	}


	public static class AllowedReflection
	{
		private static Dictionary<string, Type> NameToMonoBehaviour;

		public static void RegisterNetworkMessages(Type messagebaseType, Type networkManagerExtensions,
			string registerMethodName, bool IsServer)
		{
			if (messagebaseType.GetInterfaces().Contains(typeof(IAllowedReflection)) == false)
			{
				Loggy.Error(
					"RegisterNetworkMessages Got a message type that didn't Implement IAllowedReflection Interface");
				return;
			}

			var methodInfo =
				networkManagerExtensions.GetMethod(registerMethodName, BindingFlags.Static | BindingFlags.Public);

			if (methodInfo.GetCustomAttribute<BaseAttribute>(true) == null)
			{
				var VVNote = methodInfo.GetCustomAttribute<VVNote>(true);
				if (VVNote is not {variableHighlightl: VVHighlight.SafeToModify100})
				{
					Loggy.Error(
						"registerMethod Wasn't marked with VVNote VVHighlight.SafeToModify100 or BaseAttribute Presumed unsafe");
					return;
				}
			}

			IEnumerable<Type> types = AppDomain.CurrentDomain.GetAssemblies().SelectMany(x =>
				x.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOfOpen(messagebaseType))).ToArray();

			foreach (var type in types)
			{
				var message = Activator.CreateInstance(type);
				MethodInfo method = methodInfo.MakeGenericMethod(type, type.BaseType?.GenericTypeArguments[0]);
				method.Invoke(null, new object[] {IsServer, message});
			}
		}

		// https://stackoverflow.com/questions/457676/check-if-a-class-is-derived-from-a-generic-class
		private static bool IsSubclassOfOpen(this Type t, Type baseType)
		{
			while (t != null && t != typeof(object))
			{
				Type cur = t.IsGenericType ? t.GetGenericTypeDefinition() : t;
				if (baseType == cur)
				{
					return true;
				}

				t = t.BaseType;
			}

			return false;
		}

		public static object InvokeFunction(MethodInfo methodInfo, object instance, object[] parameters)
		{
			if (ValidateMethodInfo(methodInfo))
			{
				return methodInfo.Invoke(instance,
					BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static |
					BindingFlags.FlattenHierarchy, (Binder) null, parameters, (CultureInfo) null);
			}
			else
			{
				return null;
			}
		}

		public static T CreateInstance<T>() where T : IAllowedReflection, new()
		{
			return new T();
		}

		public static MethodInfo GetMethodInfo(Component NetworkObject, string MethodName)
		{
			//(Max): We have to manually go through all methods instead of relying on GetMethod()
			//to avoid an error that would break map loading.
			var methods = NetworkObject.GetType().GetMethods();
			foreach (var info in methods)
			{
				if (info.Name != MethodName) continue;
				if (info.GetParameters().Length > 0) continue;
				if (ValidateMethodInfo(info)) return info;
			}
			return null;
		}


		public static EventInfo GetEventInfo(Component NetworkObject, string EventName)
		{
			var EventInfo = NetworkObject.GetType().GetEvent(EventName);

			if (EventInfo.GetCustomAttribute<BaseAttribute>(true) == null)
			{
				var VVNote = EventInfo.GetCustomAttribute<VVNote>(true);
				if (VVNote is not {variableHighlightl: VVHighlight.SafeToModify100})
				{
					Type declaringType = EventInfo.DeclaringType;

					if (declaringType == null || declaringType.IsSubclassOf(typeof(Component)) == false)
					{
						return null;
					}
				}
			}

			return EventInfo;
		}


		public static Type GetTypeByName(string className)
		{
			if (NameToMonoBehaviour == null)
			{
				var Types = AppDomain.CurrentDomain.GetAssemblies()
					.Select(x => x.GetTypes().Where(t => t.IsSubclassOf(typeof(Component))));
				NameToMonoBehaviour = new Dictionary<string, Type>();
				foreach (var SubTypes in Types)
				{
					foreach (var Type in SubTypes)
					{
						NameToMonoBehaviour[Type.Name] = Type;
					}
				}
			}
			var val = NameToMonoBehaviour.GetValueOrDefault(className);
			if (val == null)
			{
				Loggy.Error($"Was unable to find class name of {className}");
			}

			return val;
		}

		public static List<string> GetEvents(MonoBehaviour EventSource)
		{
			var result = new List<string>();
			if (EventSource == null) return result;

			var type = EventSource.GetType();

			// 1) UnityEvent fields: same lookup as PopulateEventRouter (GetField(name) = public, instance + static)
			foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
			{
				if (typeof(UnityEvent).IsAssignableFrom(field.FieldType) == false) continue; // UnityEvent<T> is excluded, same as your `is UnityEvent` check
				if (IsEventFieldAllowed(field) == false) continue;
				result.Add(field.Name);
			}


			foreach (var eventInfo in type.GetEvents(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
			{
				if (eventInfo.EventHandlerType != typeof(Action)) continue; // you cast to Action
				if (result.Contains(eventInfo.Name)) continue; // a field with the same name wins in PopulateEventRouter
				result.Add(eventInfo.Name);
			}

			return result;
		}

		public static List<string> GetFunctions(MonoBehaviour FunctionTarget)
		{
			var result = new List<string>();
			if (FunctionTarget == null) return result;

			var type = FunctionTarget.GetType();

			foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
			{
				if (IsFunctionAllowed(method) == false) continue;
				if (result.Contains(method.Name)) continue; // overloads collapse to one name, since you look methods up by name only
				result.Add(method.Name);
			}

			return result;
		}

		private static bool IsFunctionAllowed(MethodInfo method)
		{
			if (method.IsSpecialName) return false;
			if (method.IsStatic) return false;
			if (method.IsGenericMethodDefinition) return false;
			if (method.ReturnType != typeof(void)) return false;
			if (method.GetParameters().Length != 0) return false;


			var declaring = method.DeclaringType;
			if (declaring == null) return false;
			if (declaring.Assembly == typeof(MonoBehaviour).Assembly) return false;
			if (declaring == typeof(object)) return false;

			return true;
		}

		private static bool IsEventFieldAllowed(FieldInfo field)
		{
			if (field.GetCustomAttribute<BaseAttribute>(true) != null) return true;

			var vvNote = field.GetCustomAttribute<VVNote>(true);
			if (vvNote is { variableHighlightl: VVHighlight.SafeToModify100 }) return true;

			if (field.IsStatic) return false;
			if (field.IsPrivate) return false;

			var declaringType = field.DeclaringType;
			return declaringType != null && declaringType.IsSubclassOf(typeof(Component));
		}

		public static void PopulateEventRouter(EventConnection Connection, bool subscribe)
		{
			if (string.IsNullOrEmpty(Connection.TargetFunction)) return;
			if (string.IsNullOrEmpty(Connection.SourceEvent)) return;
			if (Connection.SourceComponent == null) return;
			if (Connection.TargetComponent == null) return;

			var method = AllowedReflection.GetMethodInfo(Connection.TargetComponent, Connection.TargetFunction);
			if (method == null) return;
			if (IsFunctionAllowed(method) == false) return;

			var sourceType = Connection.SourceComponent.GetType();
			var field = sourceType.GetField(Connection.SourceEvent);

			// Branch 1: UnityEvent field
			if (field != null)
			{
				if (IsEventFieldAllowed(field) == false) return;

				if (field.GetValue(Connection.SourceComponent) is UnityEvent unityEvent)
				{
					var unityAction = (UnityAction) Delegate.CreateDelegate(
						typeof(UnityAction), Connection.TargetComponent, method, false);
					if (unityAction == null) return;

					if (subscribe) unityEvent.AddListener(unityAction);
					else unityEvent.RemoveListener(unityAction);
				}
				return;
			}

			// Branch 2: C# event with an Action handler
			var eventInfo = AllowedReflection.GetEventInfo(Connection.SourceComponent, Connection.SourceEvent);
			if (eventInfo == null) return;
			if (eventInfo.EventHandlerType != typeof(Action)) return;

			var action = (Action) Delegate.CreateDelegate(
				typeof(Action), Connection.TargetComponent, method, false);
			if (action == null) return;

			var accessor = subscribe ? eventInfo.GetAddMethod(true) : eventInfo.GetRemoveMethod(true);
			if (accessor == null) return;

			accessor.Invoke(Connection.SourceComponent, new object[] { action });
		}

		public static bool ValidateMethodInfo(MethodInfo methodInfo)
		{
			if (methodInfo.GetCustomAttribute<BaseAttribute>(true) != null) return true;

			var VVNote = methodInfo.GetCustomAttribute<VVNote>(true);
			if (VVNote is { variableHighlightl: VVHighlight.SafeToModify100 }) return true;
			if (methodInfo.IsStatic || methodInfo.IsPrivate) return false;

			Type declaringType = methodInfo.DeclaringType;
			return declaringType != null && declaringType.IsSubclassOf(typeof(Component));
		}


		public static void ChangeVariableClient(GameObject NetworkObject, string MonoBehaviourName, string ValueName,
			string Newvalue, bool IsInvokeFunction)
		{
			//No statics!
			//Private fields/properties set good?
			//public functions good, Private  requires VV attribute, No return

			//hummmmmm SO Nonstatic %100
			//Private yeah
			//so What they want access to
			//Token/Account
			//File access
			Component workObject = null;

			if (MonoBehaviourName.Contains("."))
			{
				workObject =
					NetworkObject.GetComponent(MonoBehaviourName.Substring(MonoBehaviourName.LastIndexOf('.') + 1));
			}
			else
			{
				workObject = NetworkObject.GetComponent(MonoBehaviourName);
			}

			var Worktype = workObject.GetType();

			if (IsInvokeFunction == false)
			{
				var infoField = Worktype.GetField(ValueName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

				if (infoField != null)
				{
					if (infoField.IsStatic) return;
					infoField.SetValue(workObject,
						Librarian.Page.DeSerialiseValue(Newvalue, infoField.FieldType));
					return;
				}


				var infoProperty = Worktype.GetProperty(ValueName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (infoProperty != null)
				{
					var Method = infoProperty.GetSetMethod();
					if (Method == null) return;
					if (Method.IsStatic) return;
					infoProperty.SetValue(workObject,
						Librarian.Page.DeSerialiseValue(Newvalue, infoProperty.PropertyType));
					return;
				}
			}
			else
			{
				var Method = Worktype.GetMethod(ValueName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
				if (Method.IsStatic) return;
				_ = InvokeFunction(Method, workObject, null);
			}
		}


		public static Dictionary<Type, List<MethodsAndAttributee<T>>> GetFunctionsWithAttribute<T>()
			where T : BaseAttribute
		{
			var result = new Dictionary<Type, List<MethodsAndAttributee<T>>>();

			var allComponentTypes = AppDomain.CurrentDomain.GetAssemblies()
				.SelectMany(s => s.GetTypes())
				.Where(s => typeof(MonoBehaviour).IsAssignableFrom(s));

			foreach (var componentType in allComponentTypes)
			{
				var attributedMethodsForType = componentType.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic |
				                                                        BindingFlags.Public |
				                                                        BindingFlags.FlattenHierarchy | BindingFlags.Static)
					.Where(m => m.GetCustomAttribute<T>(true) != null)
					.ToList();
				foreach (var Method in attributedMethodsForType)
				{
					if (result.ContainsKey(componentType) == false)
					{
						result[componentType] = new List<MethodsAndAttributee<T>>();
					}

					result[componentType].Add(new MethodsAndAttributee<T>()
					{
						MethodInfo = Method,
						Attribute = Method.GetCustomAttribute<T>(true)
					});
				}
			}

			return result;
		}

		public static string GetDescription(this Enum value)
		{
			FieldInfo fieldInfo = value.GetType().GetField(value.ToString());
			if (fieldInfo == null)
			{
				return null;
			}

			System.ComponentModel.DescriptionAttribute descriptionAttribute =
				fieldInfo.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
					.FirstOrDefault() as System.ComponentModel.DescriptionAttribute;
			return descriptionAttribute == null ? value.ToString() : descriptionAttribute.Description;
		}

		public static int GetOrder(this Enum value)
		{
			FieldInfo fieldInfo = value.GetType().GetField(value.ToString());
			OrderAttribute attribute =
				fieldInfo.GetCustomAttributes(typeof(OrderAttribute), false).FirstOrDefault() as OrderAttribute;
			return attribute == null ? -1 : attribute.Order;
		}


		public static int GetNumberOfAttributeRequireComponent(Type Type)
		{
			return Type.GetCustomAttributes(typeof(RequireComponent), true).Length;
		}

		/// <summary>
		/// Get all fields with FieldsGrabbable attribute either applied to the class or individual fields,
		/// and return a list of SafeFieldInfo containing the field's name, type, and value.
		/// </summary>
		/// <param name="obj">The object to inspect</param>
		/// <returns>List of SafeFieldInfo for fields with FieldsGrabbable attribute</returns>
		public static List<SafeFieldInfo> GetFieldsFromFieldsGrabbleAttribute(object obj)
		{
			var type = obj.GetType();
			var fields = new List<SafeFieldInfo>();

			// Check if the class itself is marked with the FieldsGrabbable attribute
			bool classHasFieldsGrabbableAttribute = type.GetCustomAttribute<SafeCanGrabFields>(true) != null;

			// Get all instance, public, and non-public fields
			var allFields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);

			foreach (var field in allFields)
			{
				// Check if the field itself has the FieldsGrabbable attribute, or if the class has it
				if (field.GetCustomAttribute<SafeCanGrabFields>(true) != null || classHasFieldsGrabbableAttribute)
				{
					// Add the field to the list of SafeFieldInfo
					fields.Add(new SafeFieldInfo(
						field.Name,
						field.FieldType,
						field.GetValue(obj),
						field,
						obj // Pass the object instance to allow SetValue to modify the correct field
					));
				}
			}

			return fields;
		}

		/// <summary>
		/// Sets the value of a property or field on the specified object if the provided value
		/// is compatible with the member's type.
		/// </summary>
		/// <param name="targetVariable">
		/// The name of the property or field to update.
		/// </param>
		/// <param name="valueToChange">
		/// The value to assign. The value must already be of a compatible type.
		/// </param>
		/// <param name="targetObject">
		/// The object containing the property or field to modify.
		/// </param>
		/// <returns>
		/// <c>true</c> if the member was found and updated; otherwise, <c>false</c>.
		/// </returns>
		public static bool SetVariable(string targetVariable, object valueToChange, object targetObject)
		{
			if (targetObject == null) return false;
			if (valueToChange == null) return false;

			var type = targetObject.GetType();

			var property = type.GetProperty(targetVariable);
			if (property != null && property.CanWrite)
			{
				if (property.PropertyType.IsInstanceOfType(valueToChange) == false) return false;
				property.SetValue(targetObject, valueToChange);
				return true;

			}

			var field = type.GetField(targetVariable);
			if (field == null) return false;
			if (field.FieldType.IsInstanceOfType(valueToChange))
			{
				field.SetValue(targetObject, valueToChange);
				return true;
			}

			if (valueToChange.GetType() != typeof(string)) return false;
			string s = (string)valueToChange;
			Tuple<Type, object> parsedValue = s.ParseString();
			if (parsedValue.Item2 == null || parsedValue.Item1 != field.FieldType) return false;
			field.SetValue(targetObject, parsedValue.Item2);
			return true;
		}
	}
}

