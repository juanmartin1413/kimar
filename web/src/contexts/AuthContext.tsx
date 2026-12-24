'use client'

import { createContext, useContext, useEffect, useState } from 'react'
import { Rol, Usuario } from '@/lib/types'
import { api } from '@/lib/api'
import * as permisos from '@/lib/permisos'

interface LoginApiResponse {
  token: string
  id: string
  nombre: string
  email: string
  rol: string
}

interface AuthContextValue {
  usuario: Usuario | null
  isInitializing: boolean
  login: (email: string, password: string) => Promise<Rol | null>
  logout: () => void
  isAdmin: boolean
  isGestor: boolean
  isVendedor: boolean
  isEncargado: boolean
  canSeeReportes: boolean
  canSeeComisiones: boolean
  canGestionarClientes: boolean
  canAnularVenta: boolean
  canCrearVenta: boolean
  canManageData: boolean
  isDeposito: boolean
  canVerStock: boolean
  canOperarStock: boolean
  canAjustarStock: boolean
  canVerPreparacion: boolean
  isRepartidor: boolean
  canVerEntregas: boolean
  canGestionarEntrega: boolean
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [usuario, setUsuario] = useState<Usuario | null>(null)
  const [isInitializing, setIsInitializing] = useState(true)

  useEffect(() => {
    const raw = localStorage.getItem('kimar_user')
    if (raw) {
      try { setUsuario(JSON.parse(raw)) } catch { /* ignore */ }
    }
    setIsInitializing(false)
  }, [])

  async function login(email: string, password: string): Promise<Rol | null> {
    try {
      const res = await api.post<LoginApiResponse>('/auth/login', { email, password })
      const user: Usuario = {
        id: res.id,
        nombre: res.nombre,
        email: res.email,
        rol: res.rol as Rol,
        activo: true,
        fechaCreacion: '',
      }
      localStorage.setItem('kimar_token', res.token)
      localStorage.setItem('kimar_user', JSON.stringify(user))
      setUsuario(user)
      return user.rol
    } catch {
      return null
    }
  }

  function logout() {
    localStorage.removeItem('kimar_token')
    localStorage.removeItem('kimar_user')
    setUsuario(null)
  }

  const rol = usuario?.rol
  const isAdmin = rol === 'admin'
  const isGestor = rol === 'gestor'
  const isVendedor = rol === 'vendedor'
  const isEncargado = rol === 'encargado'
  const isDeposito = permisos.isDeposito(rol)
  const canSeeReportes = permisos.canSeeReportes(rol)
  const canSeeComisiones = permisos.canSeeComisiones(rol)
  const canManageData = permisos.canManageData(rol)
  const canVerStock = permisos.canVerStock(rol)
  const canOperarStock = permisos.canOperarStock(rol)
  const canAjustarStock = permisos.canAjustarStock(rol)
  const canVerPreparacion = permisos.canVerPreparacion(rol)
  const isRepartidor = permisos.isRepartidor(rol)
  const canVerEntregas = permisos.canVerEntregas(rol)
  const canGestionarEntrega = permisos.canGestionarEntrega(rol)

  return (
    <AuthContext.Provider value={{
      usuario, isInitializing, login, logout,
      isAdmin, isGestor, isVendedor, isEncargado, isDeposito,
      canGestionarClientes: permisos.canGestionarClientes(rol),
      canAnularVenta: permisos.canAnularVenta(rol),
      canCrearVenta: permisos.canCrearVenta(rol),
      canSeeReportes, canSeeComisiones, canManageData, canVerStock, canOperarStock, canAjustarStock, canVerPreparacion,
      isRepartidor, canVerEntregas, canGestionarEntrega,
    }}>
      {children}
    </AuthContext.Provider>
  )
}

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be inside AuthProvider')
  return ctx
}
