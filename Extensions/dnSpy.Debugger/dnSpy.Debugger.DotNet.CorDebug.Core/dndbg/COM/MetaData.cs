/*
    Copyright (C) 2014-2019 de4dot@gmail.com

    This file is part of dnSpy

    dnSpy is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    dnSpy is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with dnSpy.  If not, see <http://www.gnu.org/licenses/>.
*/

#nullable disable
using System;
using System.Runtime.InteropServices;
#if DNSPY_COMWRAPPERS
using System.Runtime.InteropServices.Marshalling;
#endif
using System.Security;

#pragma warning disable CS0108 // Member hides inherited member; missing new keyword
#pragma warning disable CS0649
namespace dndbg.COM.MetaData {
	[Flags]
	enum CorPEKind {
		peNot = 0x00000000,
		peILonly = 0x00000001,
		pe32BitRequired = 0x00000002,
		pe32Plus = 0x00000004,
		pe32Unmanaged = 0x00000008,
		pe32BitPreferred = 0x00000010,
	}
	struct COR_FIELD_OFFSET {
		public uint FieldToken;
		public uint Offset;
	}
	struct ASSEMBLYMETADATA {
		public ushort usMajorVersion;
		public ushort usMinorVersion;
		public ushort usBuildNumber;
		public ushort usRevisionNumber;
		public IntPtr szLocale;
		public uint cbLocale;
		public IntPtr rProcessor;
		public uint ulProcessor;
		public IntPtr rOS;
		public uint ulOS;
	}
	[Guid("EE62470B-E94B-424e-9B7C-2F00C9249F93")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface IMetaDataAssemblyImport {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface IMetaDataAssemblyImport {
#endif
		[PreserveSig]
		int GetAssemblyProps(uint mda, IntPtr ppbPublicKey, IntPtr pcbPublicKey, IntPtr pulHashAlgId, IntPtr szName, uint cchName, IntPtr pchName, IntPtr pMetaData, IntPtr pdwAssemblyFlags);
		[PreserveSig]
		int GetAssemblyRefProps(uint mdar, IntPtr ppbPublicKeyOrToken, IntPtr pcbPublicKeyOrToken, IntPtr szName, uint cchName, IntPtr pchName, IntPtr pMetaData, IntPtr ppbHashValue, IntPtr pcbHashValue, IntPtr pdwAssemblyRefFlags);
		[PreserveSig]
		int GetFileProps(uint mdf, IntPtr szName, uint cchName, IntPtr pchName, IntPtr ppbHashValue, IntPtr pcbHashValue, IntPtr pdwFileFlags);
		[PreserveSig]
		int GetExportedTypeProps(uint mdct, IntPtr szName, uint cchName, IntPtr pchName, IntPtr ptkImplementation, IntPtr ptkTypeDef, IntPtr pdwExportedTypeFlags);
		[PreserveSig]
		int GetManifestResourceProps(uint mdmr, IntPtr szName, uint cchName, IntPtr pchName, IntPtr ptkImplementation, IntPtr pdwOffset, IntPtr pdwResourceFlags);
		[PreserveSig]
		int EnumAssemblyRefs(ref IntPtr phEnum, IntPtr rAssemblyRefs, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumFiles(ref IntPtr phEnum, IntPtr rFiles, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumExportedTypes(ref IntPtr phEnum, IntPtr rExportedTypes, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumManifestResources(ref IntPtr phEnum, IntPtr rManifestResources, uint cMax, out uint pcTokens);
		[PreserveSig]
		int GetAssemblyFromScope(IntPtr ptkAssembly);
		[PreserveSig]
		int FindExportedTypeByName([MarshalAs(UnmanagedType.LPWStr)] string szName, uint mdtExportedType, IntPtr ptkExportedType);
		[PreserveSig]
		int FindManifestResourceByName([MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr ptkManifestResource);
		[PreserveSig]
		void CloseEnum(IntPtr hEnum);
		[PreserveSig]
		int FindAssembliesByName([MarshalAs(UnmanagedType.LPWStr)] string szAppBase, [MarshalAs(UnmanagedType.LPWStr)] string szPrivateBin, [MarshalAs(UnmanagedType.LPWStr)] string szAssemblyName, IntPtr ppIUnk, uint cMax, IntPtr pcAssemblies);
	}
	[Guid("7DAC8207-D3AE-4C75-9B67-92801A497D44")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface IMetaDataImport {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface IMetaDataImport {
#endif
		[PreserveSig]
		int CloseEnum(IntPtr hEnum);
		[PreserveSig]
		int CountEnum(IntPtr hEnum, ref uint pulCount);
		[PreserveSig]
		int ResetEnum(IntPtr hEnum, uint ulPos);
		[PreserveSig]
		int EnumTypeDefs(ref IntPtr phEnum, IntPtr rTypeDefs, uint cMax, out uint pcTypeDefs);
		[PreserveSig]
		int EnumInterfaceImpls(ref IntPtr phEnum, uint td, IntPtr rImpls, uint cMax, out uint pcImpls);
		void EnumTypeRefs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rTypeRefs, uint cMax, ref uint pcTypeRefs);
		void FindTypeDefByName([MarshalAs(UnmanagedType.LPWStr)] string szTypeDef, uint tkEnclosingClass, out uint ptd);
		[PreserveSig]
		int GetScopeProps(IntPtr szName, uint cchName, IntPtr pchName, IntPtr pmvid);
		void GetModuleFromScope(out uint pmd);
		[PreserveSig]
		int GetTypeDefProps(uint td, IntPtr szTypeDef, uint cchTypeDef, IntPtr pchTypeDef, IntPtr pdwTypeDefFlags, IntPtr ptkExtends);
		[PreserveSig]
		int GetInterfaceImplProps(uint iiImpl, IntPtr pClass, IntPtr ptkIface);
		[PreserveSig]
		int GetTypeRefProps(uint tr, IntPtr ptkResolutionScope, IntPtr szName, uint cchName, IntPtr pchName);
		void ResolveTypeRef(uint tr, ref Guid riid, out IntPtr ppIScope, out uint ptd);
		void EnumMembers(ref IntPtr phEnum, uint cl, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] uint[] rMembers, uint cMax, out uint pcTokens);
		void EnumMembersWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rMembers, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumMethods(ref IntPtr phEnum, uint cl, IntPtr rMethods, uint cMax, out uint pcTokens);
		void EnumMethodsWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rMethods, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumFields(ref IntPtr phEnum, uint cl, IntPtr rFields, uint cMax, out uint pcTokens);
		void EnumFieldsWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rFields, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumParams(ref IntPtr phEnum, uint mb, IntPtr rParams, uint cMax, out uint pcTokens);
		void EnumMemberRefs(ref IntPtr phEnum, uint tkParent, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] uint[] rMemberRefs, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumMethodImpls(ref IntPtr phEnum, uint td, IntPtr rMethodBody, IntPtr rMethodDecl, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumPermissionSets(ref IntPtr phEnum, uint tk, uint dwActions, IntPtr rPermission, uint cMax, out uint pcTokens);
		void FindMember(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		[PreserveSig]
		int FindMethod(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		void FindField(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		void FindMemberRef(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmr);
		[PreserveSig]
		int GetMethodProps(uint mb, IntPtr pClass, IntPtr szMethod, uint cchMethod, IntPtr pchMethod, IntPtr pdwAttr, IntPtr ppvSigBlob, IntPtr pcbSigBlob, IntPtr pulCodeRVA, IntPtr pdwImplFlags);
		[PreserveSig]
		int GetMemberRefProps(uint mr, IntPtr ptk, IntPtr szMember, uint cchMember, IntPtr pchMember, IntPtr ppvSigBlob, IntPtr pbSig);
		[PreserveSig]
		int EnumProperties(ref IntPtr phEnum, uint td, IntPtr rProperties, uint cMax, out uint pcProperties);
		[PreserveSig]
		int EnumEvents(ref IntPtr phEnum, uint td, IntPtr rEvents, uint cMax, out uint pcEvents);
		[PreserveSig]
		int GetEventProps(uint ev, IntPtr pClass, IntPtr szEvent, uint cchEvent, IntPtr pchEvent, IntPtr pdwEventFlags, IntPtr ptkEventType, IntPtr pmdAddOn, IntPtr pmdRemoveOn, IntPtr pmdFire, IntPtr rmdOtherMethod, uint cMax, IntPtr pcOtherMethod);
		[PreserveSig]
		int EnumMethodSemantics(ref IntPtr phEnum, uint mb, IntPtr rEventProp, uint cMax, out uint pcEventProp);
		[PreserveSig]
		int GetMethodSemantics(uint mb, uint tkEventProp, out uint pdwSemanticsFlags);
		[PreserveSig]
		int GetClassLayout(uint td, IntPtr pdwPackSize, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] COR_FIELD_OFFSET[] rFieldOffset, int cMax, IntPtr pcFieldOffset, IntPtr pulClassSize);
		[PreserveSig]
		int GetFieldMarshal(uint tk, out IntPtr ppvNativeType, out uint pcbNativeType);
		[PreserveSig]
		int GetRVA(uint tk, out uint pulCodeRVA, IntPtr pdwImplFlags);
		[PreserveSig]
		int GetPermissionSetProps(uint pm, IntPtr pdwAction, IntPtr ppvPermission, IntPtr pcbPermission);
		[PreserveSig]
		int GetSigFromToken(uint mdSig, out IntPtr ppvSig, out uint pcbSig);
		[PreserveSig]
		int GetModuleRefProps(uint mur, IntPtr szName, uint cchName, out uint pchName);
		void EnumModuleRefs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rModuleRefs, uint cmax, out uint pcModuleRefs);
		[PreserveSig]
		int GetTypeSpecFromToken(uint typespec, out IntPtr ppvSig, out uint pcbSig);
		[PreserveSig]
		int GetNameFromToken(uint tk, out IntPtr pszUtf8NamePtr);
		void EnumUnresolvedMethods(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rMethods, uint cMax, out uint pcTokens);
		[PreserveSig]
		int GetUserString(uint stk, IntPtr szString, uint cchString, out uint pchString);
		[PreserveSig]
		int GetPinvokeMap(uint tk, IntPtr pdwMappingFlags, IntPtr szImportName, uint cchImportName, IntPtr pchImportName, IntPtr pmrImportDLL);
		void EnumSignatures(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rSignatures, uint cmax, out uint pcSignatures);
		void EnumTypeSpecs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rTypeSpecs, uint cmax, out uint pcTypeSpecs);
		void EnumUserStrings(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rStrings, uint cmax, out uint pcStrings);
		void GetParamForMethodIndex(uint md, uint ulParamSeq, out uint ppd);
		[PreserveSig]
		int EnumCustomAttributes(ref IntPtr phEnum, uint tk, uint tkType, IntPtr rCustomAttributes, uint cMax, out uint pcCustomAttributes);
		[PreserveSig]
		int GetCustomAttributeProps(uint cv, IntPtr ptkObj, out uint ptkType, out IntPtr ppBlob, out uint pcbSize);
		void FindTypeRef(uint tkResolutionScope, [MarshalAs(UnmanagedType.LPWStr)] string szName, out uint ptr);
		void GetMemberProps(uint mb, out uint pClass, IntPtr szMember, uint cchMember, out uint pchMember, out uint pdwAttr, out IntPtr ppvSigBlob, out uint pcbSigBlob, out uint pulCodeRVA, out uint pdwImplFlags, out uint pdwCPlusTypeFlag, out IntPtr ppValue, out uint pcchValue);
		[PreserveSig]
		int GetFieldProps(uint mb, IntPtr pClass, IntPtr szField, uint cchField, IntPtr pchField, IntPtr pdwAttr, IntPtr ppvSigBlob, IntPtr pcbSigBlob, IntPtr pdwCPlusTypeFlag, IntPtr ppValue, IntPtr pcchValue);
		[PreserveSig]
		int GetPropertyProps(uint prop, IntPtr pClass, IntPtr szProperty, uint cchProperty, IntPtr pchProperty, IntPtr pdwPropFlags, IntPtr ppvSig, IntPtr pbSig, IntPtr pdwCPlusTypeFlag, IntPtr ppDefaultValue, IntPtr pcchDefaultValue, IntPtr pmdSetter, IntPtr pmdGetter, IntPtr rmdOtherMethod, uint cMax, IntPtr pcOtherMethod);
		[PreserveSig]
		int GetParamProps(uint tk, IntPtr pmd, IntPtr pulSequence, IntPtr szName, uint cchName, IntPtr pchName, IntPtr pdwAttr, IntPtr pdwCPlusTypeFlag, IntPtr ppValue, IntPtr pcchValue);
		[PreserveSig]
		int GetCustomAttributeByName(uint tkObj, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr ppData, IntPtr pcbData);
		[PreserveSig]
		[return: MarshalAs(UnmanagedType.Bool)]
		bool IsValidToken(uint tk);
		[PreserveSig]
		int GetNestedClassProps(uint tdNestedClass, out uint ptdEnclosingClass);
		void GetNativeCallConvFromSig(IntPtr pvSig, uint cbSig, out uint pCallConv);
		[PreserveSig]
		int IsGlobal(uint pd, out int pbGlobal);
	}
	[Guid("FCE5EFA0-8BBA-4f8e-A036-8F2022B08466")]
#if DNSPY_COMWRAPPERS
	[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
	partial interface IMetaDataImport2 : IMetaDataImport {
#else
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown), ComImport, SuppressUnmanagedCodeSecurity]
	partial interface IMetaDataImport2 : IMetaDataImport {
#endif
		// IMetaDataImport members
#if !DNSPY_COMWRAPPERS
		[PreserveSig]
		int CloseEnum(IntPtr hEnum);
		[PreserveSig]
		int CountEnum(IntPtr hEnum, ref uint pulCount);
		[PreserveSig]
		int ResetEnum(IntPtr hEnum, uint ulPos);
		[PreserveSig]
		int EnumTypeDefs(ref IntPtr phEnum, IntPtr rTypeDefs, uint cMax, out uint pcTypeDefs);
		[PreserveSig]
		int EnumInterfaceImpls(ref IntPtr phEnum, uint td, IntPtr rImpls, uint cMax, out uint pcImpls);
		void EnumTypeRefs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rTypeRefs, uint cMax, ref uint pcTypeRefs);
		void FindTypeDefByName([MarshalAs(UnmanagedType.LPWStr)] string szTypeDef, uint tkEnclosingClass, out uint ptd);
		[PreserveSig]
		int GetScopeProps(IntPtr szName, uint cchName, IntPtr pchName, IntPtr pmvid);
		void GetModuleFromScope(out uint pmd);
		[PreserveSig]
		int GetTypeDefProps(uint td, IntPtr szTypeDef, uint cchTypeDef, IntPtr pchTypeDef, IntPtr pdwTypeDefFlags, IntPtr ptkExtends);
		[PreserveSig]
		int GetInterfaceImplProps(uint iiImpl, IntPtr pClass, IntPtr ptkIface);
		[PreserveSig]
		int GetTypeRefProps(uint tr, IntPtr ptkResolutionScope, IntPtr szName, uint cchName, IntPtr pchName);
		void ResolveTypeRef(uint tr, ref Guid riid, out IntPtr ppIScope, out uint ptd);
		void EnumMembers(ref IntPtr phEnum, uint cl, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] uint[] rMembers, uint cMax, out uint pcTokens);
		void EnumMembersWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rMembers, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumMethods(ref IntPtr phEnum, uint cl, IntPtr rMethods, uint cMax, out uint pcTokens);
		void EnumMethodsWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rMethods, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumFields(ref IntPtr phEnum, uint cl, IntPtr rFields, uint cMax, out uint pcTokens);
		void EnumFieldsWithName(ref IntPtr phEnum, uint cl, [MarshalAs(UnmanagedType.LPWStr)] string szName, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] uint[] rFields, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumParams(ref IntPtr phEnum, uint mb, IntPtr rParams, uint cMax, out uint pcTokens);
		void EnumMemberRefs(ref IntPtr phEnum, uint tkParent, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] uint[] rMemberRefs, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumMethodImpls(ref IntPtr phEnum, uint td, IntPtr rMethodBody, IntPtr rMethodDecl, uint cMax, out uint pcTokens);
		[PreserveSig]
		int EnumPermissionSets(ref IntPtr phEnum, uint tk, uint dwActions, IntPtr rPermission, uint cMax, out uint pcTokens);
		void FindMember(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		[PreserveSig]
		int FindMethod(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		void FindField(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmb);
		void FindMemberRef(uint td, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr pvSigBlob, uint cbSigBlob, out uint pmr);
		[PreserveSig]
		int GetMethodProps(uint mb, IntPtr pClass, IntPtr szMethod, uint cchMethod, IntPtr pchMethod, IntPtr pdwAttr, IntPtr ppvSigBlob, IntPtr pcbSigBlob, IntPtr pulCodeRVA, IntPtr pdwImplFlags);
		[PreserveSig]
		int GetMemberRefProps(uint mr, IntPtr ptk, IntPtr szMember, uint cchMember, IntPtr pchMember, IntPtr ppvSigBlob, IntPtr pbSig);
		[PreserveSig]
		int EnumProperties(ref IntPtr phEnum, uint td, IntPtr rProperties, uint cMax, out uint pcProperties);
		[PreserveSig]
		int EnumEvents(ref IntPtr phEnum, uint td, IntPtr rEvents, uint cMax, out uint pcEvents);
		[PreserveSig]
		int GetEventProps(uint ev, IntPtr pClass, IntPtr szEvent, uint cchEvent, IntPtr pchEvent, IntPtr pdwEventFlags, IntPtr ptkEventType, IntPtr pmdAddOn, IntPtr pmdRemoveOn, IntPtr pmdFire, IntPtr rmdOtherMethod, uint cMax, IntPtr pcOtherMethod);
		[PreserveSig]
		int EnumMethodSemantics(ref IntPtr phEnum, uint mb, IntPtr rEventProp, uint cMax, out uint pcEventProp);
		[PreserveSig]
		int GetMethodSemantics(uint mb, uint tkEventProp, out uint pdwSemanticsFlags);
		[PreserveSig]
		int GetClassLayout(uint td, IntPtr pdwPackSize, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 3)] COR_FIELD_OFFSET[] rFieldOffset, int cMax, IntPtr pcFieldOffset, IntPtr pulClassSize);
		[PreserveSig]
		int GetFieldMarshal(uint tk, out IntPtr ppvNativeType, out uint pcbNativeType);
		[PreserveSig]
		int GetRVA(uint tk, out uint pulCodeRVA, IntPtr pdwImplFlags);
		[PreserveSig]
		int GetPermissionSetProps(uint pm, IntPtr pdwAction, IntPtr ppvPermission, IntPtr pcbPermission);
		[PreserveSig]
		int GetSigFromToken(uint mdSig, out IntPtr ppvSig, out uint pcbSig);
		[PreserveSig]
		int GetModuleRefProps(uint mur, IntPtr szName, uint cchName, out uint pchName);
		void EnumModuleRefs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rModuleRefs, uint cmax, out uint pcModuleRefs);
		[PreserveSig]
		int GetTypeSpecFromToken(uint typespec, out IntPtr ppvSig, out uint pcbSig);
		[PreserveSig]
		int GetNameFromToken(uint tk, out IntPtr pszUtf8NamePtr);
		void EnumUnresolvedMethods(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rMethods, uint cMax, out uint pcTokens);
		[PreserveSig]
		int GetUserString(uint stk, IntPtr szString, uint cchString, out uint pchString);
		[PreserveSig]
		int GetPinvokeMap(uint tk, IntPtr pdwMappingFlags, IntPtr szImportName, uint cchImportName, IntPtr pchImportName, IntPtr pmrImportDLL);
		void EnumSignatures(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rSignatures, uint cmax, out uint pcSignatures);
		void EnumTypeSpecs(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rTypeSpecs, uint cmax, out uint pcTypeSpecs);
		void EnumUserStrings(ref IntPtr phEnum, [Out] [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] uint[] rStrings, uint cmax, out uint pcStrings);
		void GetParamForMethodIndex(uint md, uint ulParamSeq, out uint ppd);
		[PreserveSig]
		int EnumCustomAttributes(ref IntPtr phEnum, uint tk, uint tkType, IntPtr rCustomAttributes, uint cMax, out uint pcCustomAttributes);
		[PreserveSig]
		int GetCustomAttributeProps(uint cv, IntPtr ptkObj, out uint ptkType, out IntPtr ppBlob, out uint pcbSize);
		void FindTypeRef(uint tkResolutionScope, [MarshalAs(UnmanagedType.LPWStr)] string szName, out uint ptr);
		void GetMemberProps(uint mb, out uint pClass, IntPtr szMember, uint cchMember, out uint pchMember, out uint pdwAttr, out IntPtr ppvSigBlob, out uint pcbSigBlob, out uint pulCodeRVA, out uint pdwImplFlags, out uint pdwCPlusTypeFlag, out IntPtr ppValue, out uint pcchValue);
		[PreserveSig]
		int GetFieldProps(uint mb, IntPtr pClass, IntPtr szField, uint cchField, IntPtr pchField, IntPtr pdwAttr, IntPtr ppvSigBlob, IntPtr pcbSigBlob, IntPtr pdwCPlusTypeFlag, IntPtr ppValue, IntPtr pcchValue);
		[PreserveSig]
		int GetPropertyProps(uint prop, IntPtr pClass, IntPtr szProperty, uint cchProperty, IntPtr pchProperty, IntPtr pdwPropFlags, IntPtr ppvSig, IntPtr pbSig, IntPtr pdwCPlusTypeFlag, IntPtr ppDefaultValue, IntPtr pcchDefaultValue, IntPtr pmdSetter, IntPtr pmdGetter, IntPtr rmdOtherMethod, uint cMax, IntPtr pcOtherMethod);
		[PreserveSig]
		int GetParamProps(uint tk, IntPtr pmd, IntPtr pulSequence, IntPtr szName, uint cchName, IntPtr pchName, IntPtr pdwAttr, IntPtr pdwCPlusTypeFlag, IntPtr ppValue, IntPtr pcchValue);
		[PreserveSig]
		int GetCustomAttributeByName(uint tkObj, [MarshalAs(UnmanagedType.LPWStr)] string szName, IntPtr ppData, IntPtr pcbData);
		[PreserveSig]
		[return: MarshalAs(UnmanagedType.Bool)]
		bool IsValidToken(uint tk);
		[PreserveSig]
		int GetNestedClassProps(uint tdNestedClass, out uint ptdEnclosingClass);
		void GetNativeCallConvFromSig(IntPtr pvSig, uint cbSig, out uint pCallConv);
		[PreserveSig]
		int IsGlobal(uint pd, out int pbGlobal);
#endif
		// end of inherited members

		[PreserveSig]
		int EnumGenericParams(ref IntPtr phEnum, uint tk, IntPtr rGenericParams, uint cMax, out uint pcGenericParams);
		[PreserveSig]
		int GetGenericParamProps(uint gp, IntPtr pulParamSeq, IntPtr pdwParamFlags, IntPtr ptOwner, IntPtr reserved, IntPtr wzname, uint cchName, IntPtr pchName);
		[PreserveSig]
		int GetMethodSpecProps(uint mi, out uint tkParent, out IntPtr ppvSigBlob, out uint pcbSigBlob);
		[PreserveSig]
		int EnumGenericParamConstraints(ref IntPtr phEnum, uint tk, IntPtr rGenericParamConstraints, uint cMax, out uint pcGenericParamConstraints);
		[PreserveSig]
		int GetGenericParamConstraintProps(uint gpc, IntPtr ptGenericParam, IntPtr ptkConstraintType);
		[PreserveSig]
		int GetPEKind(out uint pdwPEKind, out uint pdwMachine);
		[PreserveSig]
		int GetVersionString(IntPtr pwzBuf, uint ccBufSize, out uint pccBufSize);
		void EnumMethodSpecs(ref IntPtr phEnum, uint tk, IntPtr rMethodSpecs, uint cMax, out uint pcMethodSpecs);
	}
}
#pragma warning restore CS0649
#pragma warning restore CS0108 // Member hides inherited member; missing new keyword
